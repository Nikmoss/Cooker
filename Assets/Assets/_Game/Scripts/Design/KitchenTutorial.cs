using UnityEngine;
using UnityEngine.InputSystem;

// A nonblocking coach for the first service ticket. It observes the actual
// food, contact, cutting and seasoning systems; it never alters gameplay state.
public sealed class KitchenTutorial : MonoBehaviour
{
    Plate plate;
    Requirement steak, fries;
    Pan skillet, fryer;
    GrabController grab;
    readonly TutorialProgress progress = new();
    bool tHeld = true, nHeld = true, pHeld = true;
    bool picked;
    float nextObservation;
    string live = "";
    GUIStyle title, body, small, label;

    public TutorialProgress Progress => progress;
    public bool Active => plate != null && steak != null && fries != null && !progress.Completed &&
                          plate.Session != null && plate.Session.OrderIndex == 0;
    public bool Showing => Active && progress.Visible;

    public void Initialize(Plate owner)
    {
        plate = owner;
        var order = plate.ActiveOrder;
        if (order != null && order.items != null)
        {
            foreach (var item in order.items)
            {
                if (item == null || item.ingredient == null) continue;
                if (item.bothSides && item.ingredient.protein > .1f) steak = item;
                if (item.ingredient.starch > .1f) fries = item;
            }
        }
        if (steak == null || fries == null) enabled = false;
    }

    void Start()
    {
        grab = Object.FindFirstObjectByType<GrabController>();
        foreach (var pan in Pan.All)
        {
            if (pan.key == Key.H) skillet = pan;
            if (pan.key == Key.K) fryer = pan;
        }
    }

    static bool Edge(bool pressed, ref bool latch)
    {
        bool edge = pressed && !latch;
        latch = pressed;
        return edge;
    }

    void LateUpdate()
    {
        if (!Active) return;
        var keyboard = Keyboard.current;
        bool toggle = Edge(keyboard != null && keyboard.tKey.isPressed, ref tHeld);
        bool next = Edge(keyboard != null && keyboard.nKey.isPressed, ref nHeld);
        bool previous = Edge(keyboard != null && keyboard.pKey.isPressed, ref pHeld);

        if (plate.Session.Phase == ServicePhase.Judged || plate.Session.Phase == ServicePhase.Finished)
        {
            progress.Observe(new TutorialObservation { served = true });
            return;
        }

        if (toggle) progress.ToggleVisible();
        if (progress.Visible)
        {
            if (next) progress.Next();
            if (previous) progress.Previous();
        }

        // Latch the pickup immediately so a quick click/drop is still seen.
        if (grab && grab.Holding) picked = true;
        if (Time.unscaledTime >= nextObservation)
        {
            nextObservation = Time.unscaledTime + .12f;
            progress.Observe(ObserveFood());
        }
    }

    TutorialObservation ObserveFood()
    {
        float steakMass = 0, steakCore = 0, steakPeak = 0;
        float firstCrust = 0, secondCrust = 0, steakSeasonedMass = 0;
        float cutMass = 0, fryMass = 0, fryCore = 0, friedMass = 0;
        int pieces = 0, goldenPieces = 0;
        bool steakInSkillet = false;
        float restedMass = 0, firstSearMass = 0, bothSearMass = 0;

        foreach (var f in FoodState.All)
        {
            if (f == null || f.amount <= .001f) continue;
            if (f.data == steak.ingredient)
            {
                steakMass += f.amount;
                steakCore += f.core * f.amount;
                steakPeak += f.DonenessCore * f.amount;
                bool first = false, both = false;
                float high = 0, low = 0;
                for (int i = 0; i < 6; i += 2)
                {
                    float larger = Mathf.Max(f.browning[i], f.browning[i+1]);
                    float smaller = Mathf.Min(f.browning[i], f.browning[i+1]);
                    high = Mathf.Max(high, larger);
                    low = Mathf.Max(low, smaller);
                    first |= larger >= steak.minCrust;
                    both |= smaller >= steak.minCrust;
                }
                firstCrust += high * f.amount;
                secondCrust += low * f.amount;
                if (first) firstSearMass += f.amount;
                if (both) bothSearMass += f.amount;
                if (SeasonedBoth(f, steak)) steakSeasonedMass += f.amount;
                bool inSkillet = skillet != null && skillet.Contains(f);
                steakInSkillet |= inSkillet;
                if (!inSkillet && f.DonenessCore >= steak.minCore-3f)
                    restedMass += f.amount;
            }
            else if (f.data == fries.ingredient)
            {
                pieces++;
                fryMass += f.amount;
                fryCore += f.core*f.amount;
                // The mass threshold prevents one perfect tiny fry from
                // completing the whole tutorial.
                if (f.isCut[0] || f.isCut[1] || f.isCut[2] || f.isCut[3] || f.isCut[4] || f.isCut[5])
                    cutMass += f.amount;
                float largest = 0, runner = 0;
                for (int i = 0; i < 6; i++)
                {
                    float c = f.browning[i];
                    if (c > largest) { runner = largest; largest = c; }
                    else if (c > runner) runner = c;
                }
                float crust = (largest+runner)*.5f;
                if (f.DonenessCore >= fries.minCore && f.DonenessCore <= fries.maxCore &&
                    crust >= fries.minCrust && crust <= fries.maxCrust && largest <= 1.5f)
                {
                    friedMass += f.amount;
                    goldenPieces++;
                }
            }
        }

        float sm = Mathf.Max(1f, steakMass), fm = Mathf.Max(1f, fryMass);
        string steakStatus = $"Steak core {steakCore/sm:0}°C  |  crust {firstCrust/sm:0.00} / {secondCrust/sm:0.00}";
        string fryStatus = $"Fries {goldenPieces}/{pieces} ready  |  core {fryCore/fm:0}°C";
        if (progress.Step == TutorialStep.SeasonSteak)
            live = DoseSummary(steak, true);
        else if (progress.Step == TutorialStep.SeasonAndServe)
            live = DoseSummary(fries, false);
        else if ((int)progress.Step >= (int)TutorialStep.CutPotato)
            live = progress.Step == TutorialStep.FryPotato && fryer != null
                ? $"{fryStatus}   •   fryer {fryer.temperature:0}°C"
                : $"{fryStatus}   •   steak peak {steakPeak/sm:0}°C";
        else live = steakStatus;

        return new TutorialObservation {
            pickedFood = picked,
            steakSeasoned = steakSeasonedMass >= Mathf.Max(1f,steak.minAmount),
            steakCooking = steakInSkillet && skillet != null && skillet.on,
            firstSear = firstSearMass >= Mathf.Max(1f,steak.minAmount),
            bothSeared = bothSearMass >= Mathf.Max(1f,steak.minAmount),
            steakRestingReady = restedMass >= Mathf.Max(1f,steak.minAmount),
            potatoCut = pieces >= 4 && cutMass >= Mathf.Max(1f,fries.minAmount),
            friesReady = friedMass >= Mathf.Max(1f,fries.minAmount)
        };
    }

    // Expose approximate dose targets rather than instructing a fixed shake
    // duration, since the actual spray depends on height and aim.
    static string DoseSummary(Requirement r, bool bothFaces)
    {
        if (r.seasonings == null) return "";
        string result = "";
        foreach (var need in r.seasonings)
        {
            if (need == null || need.seasoning == null) continue;
            float total = 0, a = 0, b = 0;
            foreach (var food in FoodState.All)
            {
                if (!food || food.data != r.ingredient || food.amount <= 0f) continue;
                total += food.amount;
                if (bothFaces)
                {
                    // The initial steak's broad faces are local 0 and 1,
                    // regardless of the player's current world rotation.
                    a += food.Level(need.seasoning,0)*food.amount;
                    b += food.Level(need.seasoning,1)*food.amount;
                }
                else
                    for (int face=0; face<6; face++)
                        a += food.Level(need.seasoning,face)*food.amount;
            }
            float mass = Mathf.Max(1f,total);
            if (result.Length > 0) result += "     •     ";
            string dose = bothFaces ? $"{a/mass:0.0}/{b/mass:0.0}" : $"{a/mass:0.0}";
            result += $"{need.seasoning.name}: {dose} (target {need.min:0.#}–{need.max:0.#})";
        }
        return result;
    }

    static bool SeasonedBoth(FoodState food, Requirement requirement)
    {
        if (requirement.seasonings == null || requirement.seasonings.Length == 0) return true;
        for (int side = 0; side < 6; side += 2)
        {
            bool correct = true;
            foreach (var need in requirement.seasonings)
            {
                if (need == null || need.seasoning == null) continue;
                correct &= food.Level(need.seasoning, side) >= need.min &&
                           food.Level(need.seasoning, side+1) >= need.min;
            }
            if (correct) return true;
        }
        return false;
    }

    (string heading, string instruction) Tip()
    {
        switch (progress.Step)
        {
            case TutorialStep.Pickup:
                return ("Welcome, chef!", "Pick up an ingredient with LEFT CLICK; move the mouse and click again to place it at the green footprint. F flips a held steak.");
            case TutorialStep.SeasonSteak:
                return ("Season the steak", "Hold SPACE with salt and pepper over one broad face. Watch the two dose readings below. Pick up the steak, press F, drop it, and season the other face.");
            case TutorialStep.SearFirstFace:
                return ("Heat the skillet (right)", $"H turns the skillet on. High heat sears best; optionally hold SPACE briefly with the oil bottle over the pan. Place steak and brown one face to {steak.minCrust:0.0} crust.");
            case TutorialStep.SearSecondFace:
                return ("Flip and sear", $"Pick up the steak, press F to flip it, then drop it back in the skillet. Aim for {steak.minCrust:0.0}+ crust on both broad faces without burning.");
            case TutorialStep.BasteAndRest:
                return ("Butter, baste and rest", $"Add the butter cube, then hold B while the steak is in the skillet. Remove around {steak.minCore-3:0}–{steak.minCore:0}°C core; it keeps cooking while resting.");
            case TutorialStep.CutPotato:
                return ("Cut the potato", "Aim at the potato and press C when the green cut line appears. R changes direction. Cut into at least four equal pieces; the preview snaps to the midpoint.");
            case TutorialStep.FryPotato:
                return ("Fry until golden (back)", $"K turns on the fryer. Shift+click a potato piece to gather the batch, drop at the green outlines. Remove when golden and core reaches {fries.minCore:0}°C.");
            default:
                return ("Season and serve", "Season fries with SPACE and check the dose targets. Put the rested steak and fries on the dark plate. ENTER serves; read the feedback and ENTER starts the next customer.");
        }
    }

    void OnGUI()
    {
        if (!Active) return;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = true };
            body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            label = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
        }
        float scale = Mathf.Min(1f, Screen.width/1100f);
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        int oldDepth = GUI.depth;
        GUI.depth = -8;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
        float w = Screen.width/scale;
        float panelW = Mathf.Min(570f,w-350f);
        if (!Showing)
        {
            Panel(new Rect(10,58,158,24),new Color(.07f,.09f,.10f,.88f));
            GUI.Label(new Rect(17,60,146,22),"T  Show kitchen coach",small);
        }
        else
        {
            var tip = Tip();
            Panel(new Rect(10,58,panelW,140),new Color(.07f,.09f,.10f,.94f));
            Panel(new Rect(10,58,4,140),new Color(.24f,.78f,.61f,1f));
            GUI.Label(new Rect(22,62,panelW-24,20),
                $"KITCHEN COACH     {(int)progress.Step+1}/{TutorialProgress.StepCount}",label);
            GUI.Label(new Rect(22,81,panelW-24,25),tip.heading,title);
            GUI.Label(new Rect(22,108,panelW-24,53),tip.instruction,body);
            GUI.Label(new Rect(22,157,panelW-24,20),live,small);
            GUI.Label(new Rect(22,174,panelW-24,20),"T Hide   ·   N Next tip   ·   P Previous   ·   F1 Detailed stats",small);
        }
        GUI.matrix = oldMatrix;
        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }

    static void Panel(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color = old;
    }
}
