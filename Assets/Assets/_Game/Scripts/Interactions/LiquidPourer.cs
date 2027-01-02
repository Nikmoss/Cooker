using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(Grabbable), typeof(Collider))]
public class LiquidPourer : MonoBehaviour
{
    public LiquidData contents;
    [Min(0f)] public float remainingGrams = 500f;
    [Min(1f)] public float gramsPerSecond = 80f;

    Collider bottleCollider;
    Transform compensation, tilt;
    Vector3 mouthLocal;
    GameObject streamObject;
    MeshRenderer streamRenderer;
    Mesh streamMesh;
    Material streamMaterial;
    Pan target;
    MixBowl bowlTarget;
    float lastAccepted;
    string blockedReason;
    const int ArcSteps = 12;
    const int RingSides = 8;
    const float TiltSpeed = 900f;
    readonly List<Vector3> vertices = new(256);
    readonly List<Vector3> normals = new(256);
    readonly List<Vector2> uv = new(256);
    readonly List<int> indices = new(768);
    readonly Collider[] mouthObstacles = new Collider[12];

    public bool IsHeld => bottleCollider != null && !bottleCollider.enabled;
    public bool IsPouring => streamRenderer != null && streamRenderer.enabled;
    public Vector3 MouthPosition => tilt ? tilt.TransformPoint(mouthLocal) : transform.position;
    public Vector3 LastImpact { get; private set; }
    public float LastAccepted => lastAccepted;
    public Mesh StreamMesh => streamMesh;

    void Awake()
    {
        bottleCollider = GetComponent<Collider>();
        // Keep world-space liquid geometry outside the nonuniformly scaled
        // grabbable bottle hierarchy. The player's physical root is untouched.
        streamObject = new GameObject("Pour stream ("+name+")");
        streamMesh = new Mesh { name = "Curved liquid stream" };
        streamMesh.MarkDynamic();
        streamObject.AddComponent<MeshFilter>().sharedMesh = streamMesh;
        streamRenderer = streamObject.AddComponent<MeshRenderer>();
        streamRenderer.shadowCastingMode = ShadowCastingMode.Off;
        streamRenderer.receiveShadows = true;
        streamRenderer.enabled = false;
    }

    public void Configure(LiquidData data, float grams)
    {
        contents = data;
        remainingGrams = grams;
        if (data != null && data.material != null)
            GetComponent<Renderer>().sharedMaterial = data.material;
        SetStreamMaterial();
    }

    void SetStreamMaterial()
    {
        if (streamMaterial) Destroy(streamMaterial);
        streamMaterial = null;
        if (!contents || !contents.material || !streamRenderer) return;
        streamMaterial = new Material(contents.material) { name = contents.liquidName + " flowing stream" };
        if (streamMaterial.HasProperty("_BaseColor"))
        {
            Color c = streamMaterial.GetColor("_BaseColor");
            c.a = Mathf.Max(c.a,.72f);
            streamMaterial.SetColor("_BaseColor",c);
        }
        if (streamMaterial.HasProperty("_Smoothness")) streamMaterial.SetFloat("_Smoothness",.86f);
        streamRenderer.sharedMaterial = streamMaterial;
    }

    void Start()
    {
        if (!streamMaterial) SetStreamMaterial();
    }

    // Existing FBX renderers were placed by KitchenPropsArt under "Cooker Art".
    // Reparent only the visual, compensating the physical proxy's unequal
    // x/y/z scale before rotation so the bottle never shears during tipping.
    void PrepareArt()
    {
        if (tilt) return;
        Transform art = transform.Find("Cooker Art");
        if (!art)
        {
            // Fall back to the existing proxy mesh if the model was missing.
            var proxy = GetComponent<MeshFilter>();
            var renderer = GetComponent<Renderer>();
            if (!proxy || !renderer) return;
            var model = new GameObject("Bottle proxy visual");
            model.transform.SetParent(transform,false);
            model.AddComponent<MeshFilter>().sharedMesh = proxy.sharedMesh;
            model.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            renderer.enabled = false;
            art = model.transform;
        }
        // Preserve the expected top-level art child name used by installation.
        art.name = "Bottle model";
        compensation = new GameObject("Cooker Art").transform;
        compensation.SetParent(transform,false);
        Vector3 scale = transform.lossyScale;
        compensation.localScale = new Vector3(1f/Mathf.Max(.000001f,Mathf.Abs(scale.x)),
                                               1f/Mathf.Max(.000001f,Mathf.Abs(scale.y)),
                                               1f/Mathf.Max(.000001f,Mathf.Abs(scale.z)));
        tilt = new GameObject("Pour tilt").transform;
        tilt.SetParent(compensation,false);
        art.SetParent(tilt,true);
        // Measure the actual imported bottle's top in neutral pivot space,
        // not an assumed world offset from the old collider centre.
        mouthLocal = new Vector3(0f,.065f,0f);
        float highest = float.NegativeInfinity;
        foreach (var filter in art.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh) continue;
            Bounds b = filter.sharedMesh.bounds;
            Vector3 min = Vector3.one * float.PositiveInfinity;
            Vector3 max = Vector3.one * float.NegativeInfinity;
            for (int ix=0;ix<2;ix++)
            for (int iy=0;iy<2;iy++)
            for (int iz=0;iz<2;iz++)
            {
                var corner = new Vector3(ix==0?b.min.x:b.max.x, iy==0?b.min.y:b.max.y, iz==0?b.min.z:b.max.z);
                Vector3 p = tilt.InverseTransformPoint(filter.transform.TransformPoint(corner));
                min = Vector3.Min(min,p); max = Vector3.Max(max,p);
            }
            if (max.y <= highest) continue;
            highest = max.y;
            mouthLocal = new Vector3((min.x+max.x)*.5f,max.y+.0005f,(min.z+max.z)*.5f);
        }
    }

    void LateUpdate()
    {
        lastAccepted = 0f;
        blockedReason = null;
        // First LateUpdate runs after the supplies' Start/Install pass.
        PrepareArt();
        if (!IsHeld)
        {
            target = null; bowlTarget=null;
            if (tilt) tilt.localRotation = Quaternion.identity;
            HideStream();
            return;
        }
        bowlTarget = contents && (contents.liquidName=="Water"||contents.liquidName=="Oil") ?
            MixBowl.FindTarget(transform.position):null;
        target = FindTarget();
        if(bowlTarget&&(!target||bowlTarget.SurfaceY>=target.LocalLiquidSurfaceY(transform.position)))target=null;
        else bowlTarget=null;
        bool wantsPour = (target != null||bowlTarget!=null) && remainingGrams > .001f && contents != null &&
            Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
        if (!tilt)
        {
            HideStream();
            return;
        }

        // Tilt toward the pan centre, retaining a downward-facing neck. The
        // unit-scale wrapper isolates this rotation from the proxy collider.
        Quaternion goal = Quaternion.identity;
        if (wantsPour)
        {
            Vector3 toward = (bowlTarget?bowlTarget.transform.position:target.transform.position) - transform.position;
            toward.y = 0;
            float offset=toward.magnitude;
            if (toward.sqrMagnitude < .0001f)
            {
                toward = transform.forward;
                toward.y = 0f;
                if (toward.sqrMagnitude < .0001f) toward = Vector3.forward;
            }
            // Narrow bowl: when already centred, point the neck downward
            // instead of throwing the stream past the far rim. Broad pans
            // preserve their existing nearly-horizontal tilt.
            float sideways=bowlTarget?Mathf.Lerp(.12f,.91f,Mathf.Clamp01(offset/.10f)):.97f;
            float downward=bowlTarget?Mathf.Sqrt(1f-sideways*sideways):.26f;
            Vector3 aim = (toward.normalized * sideways + Vector3.down * downward).normalized;
            goal = Quaternion.FromToRotation(Vector3.up, compensation.InverseTransformDirection(aim));
        }
        tilt.localRotation = Quaternion.RotateTowards(tilt.localRotation,goal,TiltSpeed*Time.deltaTime);

        if (!wantsPour || Vector3.Dot(tilt.up,Vector3.down) < .055f)
        {
            HideStream();
            return;
        }

        Vector3 origin = MouthPosition;
        Vector3 velocity = tilt.up * PourTrajectory.LaunchSpeed;
        Physics.SyncTransforms();
        if (!TryResolveImpact(target,bowlTarget,origin,velocity,out Vector3 impact,out float duration))
        {
            blockedReason = bowlTarget?"Aim at the open bowl":"Aim at an open spot in pan";
            HideStream();
            return;
        }
        // The narrow stream into a mixing bowl is deliberately metered;
        // the existing pan flow remains unchanged.
        float rate=bowlTarget&&contents.liquidName=="Oil"?Mathf.Min(gramsPerSecond,24f):gramsPerSecond;
        float requested = Mathf.Min(remainingGrams, rate * Time.deltaTime);
        lastAccepted = bowlTarget?Transfer(bowlTarget,requested):Transfer(target, requested, impact);
        if (lastAccepted <= 0f)
        {
            HideStream();
            return;
        }
        LastImpact = impact;
        // Same endpoint is used by the mesh and the authoritative accepted
        // mass. A full/blocked/unsupported pan cannot create a ghost stream.
        if (streamMaterial) BuildStream(origin, velocity, duration, impact,
                                         Mathf.Sqrt(Mathf.Clamp01(lastAccepted/Mathf.Max(.000001f,gramsPerSecond*Time.deltaTime))));
        else HideStream();
    }

    // Source branch uses nominal surface height. Spatial-liquid integration
    // can replace this function with pan.LocalLiquidSurfaceY(point).
    static float SurfaceYAt(Pan pan, MixBowl bowl, Vector3 point) => bowl?bowl.SurfaceY:pan.LocalLiquidSurfaceY(point);

    bool TryResolveImpact(Pan pan, MixBowl bowl, Vector3 origin, Vector3 velocity, out Vector3 impact, out float duration)
    {
        impact = origin; duration = 0f;
        // Re-evaluate the height at the predicted XZ landing; this supports
        // a future nonuniform liquid surface rather than a ghost centre plane.
        float y = SurfaceYAt(pan,bowl,origin);
        for (int i=0;i<3;i++)
        {
            if (!PourTrajectory.TryLand(origin,velocity,y,out impact,out duration)) return false;
            y = SurfaceYAt(pan,bowl,impact);
        }
        if (!(bowl?bowl.CanReceiveAt(impact):pan.CanReceivePour(impact))) return false;

        // A ray born inside a collider can miss the entry point; explicitly
        // block at the mouth, then trace the descending arc in small segments.
        int obstacles = Physics.OverlapSphereNonAlloc(origin,.002f,mouthObstacles,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for (int i=0;i<obstacles;i++)
            if (mouthObstacles[i] && mouthObstacles[i] != bottleCollider) return false;
        Vector3 previous = origin;
        for (int i=1;i<=ArcSteps;i++)
        {
            float t = duration*i/ArcSteps;
            Vector3 next = i==ArcSteps ? impact : PourTrajectory.Position(origin,velocity,t);
            if (Physics.Linecast(previous,next,out RaycastHit hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                // A food already in this vessel can catch the stream and
                // drip into the pan. Non-pan obstacles (other utensils,
                // tabletop, another pan, etc.) cannot receive ghost liquid.
                bool panSurface = pan&&hit.collider&&hit.collider.GetComponentInParent<Pan>()==pan;
                bool foodInPan = pan&&hit.collider&&hit.collider.TryGetComponent(out FoodState food)&&pan.Contains(food);
                bool bowlSurface=bowl&&hit.collider&&hit.collider.GetComponentInParent<MixBowl>()==bowl;
                if (!panSurface && !foodInPan && !bowlSurface) return false;
                Vector3 horizontal = hit.point;
                horizontal.y = SurfaceYAt(pan,bowl,hit.point);
                if (!(bowl?bowl.CanReceiveAt(horizontal):pan.CanReceivePour(horizontal))) return false;
                float segment = Vector3.Distance(previous,next);
                float fraction = segment > .000001f ? Mathf.Clamp01(hit.distance/segment) : 0f;
                duration = duration * (i-1+fraction) / ArcSteps;
                impact = hit.point;
                return duration > .001f;
            }
            previous = next;
        }
        return true;
    }

    float Transfer(Pan pan, float requestedGrams, Vector3 impact)
    {
        if (!pan || !contents || requestedGrams <= 0f) return 0f;
        float requested = Mathf.Min(remainingGrams,requestedGrams);
        if (requested <= 0f) return 0f;
        float accepted = pan.AddLiquid(contents,requested,20f,impact);
        remainingGrams = Mathf.Max(0f,remainingGrams-accepted);
        return accepted;
    }

    float Transfer(MixBowl bowl,float requestedGrams)
    {
        if(!bowl||!contents||requestedGrams<=0)return 0;
        if(contents.liquidName!="Water"&&contents.liquidName!="Oil")return 0;
        float accepted=bowl.Add(contents.liquidName=="Water"?MixIngredient.Water:MixIngredient.Oil,
            Mathf.Min(remainingGrams,requestedGrams),20f);
        remainingGrams=Mathf.Max(0,remainingGrams-accepted);
        return accepted;
    }
    public float PourInto(MixBowl bowl,float requestedGrams)=>Transfer(bowl,requestedGrams);

    // Legacy direct simulation/test entry point; player input uses the
    // trajectory-validated Transfer path above, never this unconstrained helper.
    public float PourInto(Pan pan, float requestedGrams)
    {
        return Transfer(pan,requestedGrams,transform.position);
    }

    Pan FindTarget()
    {
        Pan best = null;
        float highest = float.NegativeInfinity;
        foreach (Pan pan in Pan.All)
        {
            if (pan == null || !pan.CanReceivePour(transform.position)) continue;
            if (pan.LiquidSurfaceY > highest)
            {
                best = pan;
                highest = pan.LiquidSurfaceY;
            }
        }
        return best;
    }

    void BuildStream(Vector3 origin,Vector3 velocity,float duration,Vector3 impact,float strength)
    {
        vertices.Clear(); normals.Clear(); uv.Clear(); indices.Clear();
        for (int i=0;i<=ArcSteps;i++)
        {
            float f = i/(float)ArcSteps, t = f*duration;
            Vector3 center = i==ArcSteps ? impact : PourTrajectory.Position(origin,velocity,t);
            Vector3 tangent = (velocity+Vector3.down*PourTrajectory.Gravity*t).normalized;
            Vector3 side = Vector3.Cross(tangent, Vector3.forward).normalized;
            if (side.sqrMagnitude < .001f) side = Vector3.Cross(tangent,Vector3.right).normalized;
            Vector3 other = Vector3.Cross(tangent,side).normalized;
            // Thinning as the stream accelerates; tiny rhythmic variation
            // keeps the glossy tube from looking like a rigid plastic rod.
            float radius = Mathf.Lerp(.0055f,.0028f,f) * strength *
                           (1f + .07f*Mathf.Sin(f*20f-Time.time*14f));
            for (int j=0;j<RingSides;j++)
            {
                float angle = 2f*Mathf.PI*j/RingSides;
                Vector3 radial = side*Mathf.Cos(angle)+other*Mathf.Sin(angle);
                vertices.Add(center+radial*radius);
                normals.Add(radial);
                uv.Add(new Vector2(j/(float)RingSides,f));
            }
        }
        for (int i=0;i<ArcSteps;i++)
        for (int j=0;j<RingSides;j++)
        {
            int k = i*RingSides+j, next = i*RingSides+(j+1)%RingSides;
            int k2 = k+RingSides, next2 = next+RingSides;
            // Both ring strips have outward normals and consistent winding.
            indices.Add(k); indices.Add(next); indices.Add(k2);
            indices.Add(next); indices.Add(next2); indices.Add(k2);
        }

        // Four tiny detached beads trail the lower stream. They are purely
        // decorative and exist only on a frame that actually transferred mass.
        if (duration > .04f && strength > .15f)
        for (int i=0;i<4;i++)
        {
            float f = .48f+.46f*Mathf.Repeat(Time.time*4.1f+i*.29f,1f);
            Vector3 p = PourTrajectory.Position(origin,velocity,duration*f);
            float a = i*2.39f + Time.time*4f;
            p += new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)) * (.006f*f*strength);
            AddDroplet(p,(.0014f+.00035f*i)*strength);
        }
        streamMesh.Clear();
        streamMesh.SetVertices(vertices);
        streamMesh.SetNormals(normals);
        streamMesh.SetUVs(0,uv);
        streamMesh.SetTriangles(indices,0,false);
        streamMesh.RecalculateBounds();
        streamRenderer.enabled = true;
    }

    void AddDroplet(Vector3 p,float r)
    {
        // A tiny octahedral bead, stretched slightly downward along gravity.
        Vector3 top = p+Vector3.up*r*1.35f, bottom = p+Vector3.down*r*1.35f;
        Vector3 Around(int i) => p+(i==0?Vector3.right:i==1?Vector3.forward:
                                      i==2?Vector3.left:Vector3.back)*r;
        void Face(Vector3 a,Vector3 b,Vector3 c)
        {
            // Sphere-like normals from the centre avoid normalizing
            // sub-millimetre triangle cross products below Unity epsilon.
            int k = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add((a-p).normalized); normals.Add((b-p).normalized); normals.Add((c-p).normalized);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
            indices.Add(k); indices.Add(k+1); indices.Add(k+2);
        }
        for (int i=0;i<4;i++)
        {
            int j = (i+1)%4;
            Face(Around(i),top,Around(j));
            Face(Around(i),Around(j),bottom);
        }
    }

    void HideStream()
    {
        if (streamRenderer) streamRenderer.enabled = false;
    }

    void OnDisable()
    {
        if (tilt) tilt.localRotation = Quaternion.identity;
        HideStream();
    }

    void OnDestroy()
    {
        if (streamObject) Destroy(streamObject);
        if (streamMesh) Destroy(streamMesh);
        if (streamMaterial) Destroy(streamMaterial);
    }

    void OnGUI()
    {
        if (!IsHeld || contents == null) return;
        string action = bowlTarget ?
            (remainingGrams<=.001f?"Empty":bowlTarget.Batch.Room<=.001f?"Bowl full":
                blockedReason??(lastAccepted>0?"Pouring into mixing bowl":"Hold SPACE over mixing bowl")) :
            target == null ? "Move above pan or bowl" :
            remainingGrams <= .001f ? "Empty" :
            target.level >= target.maxLiquidLevel - .00001f ? "Pan full" :
            blockedReason ?? (lastAccepted > 0f ? $"Pouring into {target.name}" : $"Hold SPACE over {target.name}");
        GUI.Label(new Rect(Screen.width - 320,10,310,26),
            $"{contents.liquidName}: {remainingGrams:0}g | {action}");
    }
}
