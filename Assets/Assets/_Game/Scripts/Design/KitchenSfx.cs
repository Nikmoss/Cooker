using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum KitchenSound
{
    WaterPour, OilPour, SplashCold, SplashHot, EggCrack, EggPeel, Whisk,
    MixerMotor, Crumbs, WetDip, RoomTone, WoodClick, ServeTap
}

// Optional original audio polish observes successful gameplay state changes.
// No liquid/ingredient/cooking input is changed and no source clip is replaced.
[DefaultExecutionOrder(1000)]
public sealed class KitchenSfx : MonoBehaviour
{
    const string ResourceFolder="CookerAudio/";
    const int ShotVoices=8;
    static readonly Dictionary<KitchenSound,AudioClip> cache=new();
    static KitchenSfx instance;
    public static KitchenSfx Instance=>instance;

    sealed class ImpactState
    {
        public int sequence;
        public float changed=-10f,lastShot=-10f;
    }
    sealed class BowlState
    {
        public float mass,shell,mixing;
        public AudioSource whisk;
    }

    sealed class JarAudio
    {
        public AudioSource loop;
        public float lastDryShot=-10f;
    }
    readonly Dictionary<MixJar,JarAudio> jars=new();
    readonly List<MixJar> missingJars=new();
    readonly Dictionary<LiquidPourer,AudioSource> pours=new();
    readonly Dictionary<Pan,ImpactState> impacts=new();
    readonly Dictionary<EggState,EggForm> eggs=new();
    readonly Dictionary<EggBowl,BowlState> bowls=new();
    readonly List<LiquidPourer> missingPours=new();
    readonly List<Pan> missingPans=new();
    readonly List<EggState> missingEggs=new();
    readonly List<EggBowl> missingBowls=new();
    readonly AudioSource[] oneShots=new AudioSource[ShotVoices];
    readonly float[] shotStarted=new float[ShotVoices];
    AudioSource room;
    Plate plate;
    ServicePhase? previousPhase;
    float discoverAt;
    uint pitchNoise=0x9E3779B9u;

    // Read-only diagnostics for actual Unity input/scene-reset verification.
    public int ActivePourLoops { get; private set; }
    public int ActiveWhiskLoops { get; private set; }
    public int OneShotsPlayed { get; private set; }
    public KitchenSound LastOneShot { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearStatic()
    {
        SceneManager.sceneLoaded-=OnSceneLoaded;
        instance=null;
        cache.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void HookSceneLoads()
    {
        SceneManager.sceneLoaded-=OnSceneLoaded;
        SceneManager.sceneLoaded+=OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InitialScene()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(),LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!="Kitchen" || instance) return;
        var root=new GameObject("Kitchen SFX");
        if(root.scene!=scene && scene.IsValid() && scene.isLoaded)
            SceneManager.MoveGameObjectToScene(root,scene);
        root.AddComponent<KitchenSfx>();
    }

    // Reusable clip and bounded loop API for stations (mixer, dredge trays,
    // future sauce, subtitles/UI): no gameplay events are synthesized here.
    public static AudioClip Clip(KitchenSound sound)
    {
        if(cache.TryGetValue(sound,out AudioClip clip) && clip) return clip;
        clip=Resources.Load<AudioClip>(ResourceFolder+sound.ToString());
        if(clip)cache[sound]=clip;
        return clip;
    }

    static AudioSource NewSource(Transform parent,string label,float spatial)
    {
        var voice=new GameObject(label);
        if(parent)voice.transform.SetParent(parent,false);
        var source=voice.AddComponent<AudioSource>();
        source.playOnAwake=false;
        source.volume=0f;
        source.spatialBlend=Mathf.Clamp01(spatial);
        source.dopplerLevel=0f;
        source.rolloffMode=AudioRolloffMode.Linear;
        source.minDistance=.7f;
        source.maxDistance=5f;
        return source;
    }

    public static AudioSource CreateLoop(Transform owner,KitchenSound sound,float spatialBlend=.22f)
    {
        AudioClip clip=Clip(sound);
        if(!clip || !owner)return null;
        var src=NewSource(owner,"SFX loop "+sound,spatialBlend);
        src.clip=clip;src.loop=true;src.priority=140;
        return src;
    }

    // Sources remain playing during a smooth release; no abrupt clicks when
    // SPACE/M is released or accepted capacity reaches zero.
    public static void DriveLoop(AudioSource source,bool active,float targetVolume,
                                 float attack=3.0f,float release=1.8f,float pitch=1f)
    {
        if(!source || !source.clip)return;
        float dt=Time.unscaledDeltaTime;
        float target=active?Mathf.Clamp(targetVolume,0f,.65f):0f;
        if(target>.0001f&&!source.isPlaying)source.Play();
        source.volume=KitchenSfxPolicy.Fade(source.volume,active,targetVolume,attack,release,dt);
        source.pitch=Mathf.MoveTowards(source.pitch,Mathf.Clamp(pitch,.70f,1.35f),2.0f*dt);
        if(target<=0f && source.volume<=.0001f && source.isPlaying)source.Stop();
    }

    public static bool PlayAt(KitchenSound sound,Vector3 position,float volume=.24f)
        => instance && instance.Emit(sound,position,volume,.24f);

    public static bool PlayUi(KitchenSound sound=KitchenSound.WoodClick,float volume=.20f)
    {
        if(instance)return instance.Emit(sound,Vector3.zero,volume,0f);
        // Optional MainMenu buttons can use the same original clip. A short
        // standalone one-shot survives a scene change, then destroys itself.
        AudioClip clip=Clip(sound);
        if(!clip)return false;
        var src=NewSource(null,"UI SFX "+sound,0f);
        DontDestroyOnLoad(src.gameObject);
        src.clip=clip;src.volume=Mathf.Clamp(volume,0f,.65f);
        src.Play();Destroy(src.gameObject,clip.length+.1f);
        return true;
    }

    void Awake()
    {
        if(instance && instance!=this){Destroy(gameObject);return;}
        instance=this;
        // A small fixed pool, not one temporary object per splash.
        for(int i=0;i<oneShots.Length;i++)
        {
            oneShots[i]=NewSource(transform,"SFX voice "+i,.24f);
            oneShots[i].priority=100;
            shotStarted[i]=-10f;
        }
        room=CreateLoop(transform,KitchenSound.RoomTone,0f);
        if(room)room.priority=210;
    }

    float Variation()
    {
        // Private local random stream so audio never changes the game's RNG.
        pitchNoise^=pitchNoise<<13;pitchNoise^=pitchNoise>>17;pitchNoise^=pitchNoise<<5;
        return .96f+.08f*((pitchNoise&0xffffu)/65535f);
    }

    bool Emit(KitchenSound sound,Vector3 position,float volume,float spatial)
    {
        AudioClip clip=Clip(sound);
        if(!clip || volume<=0f)return false;
        int choice=-1;
        float oldest=float.PositiveInfinity;
        for(int i=0;i<oneShots.Length;i++)
        {
            var voice=oneShots[i];
            if(!voice)continue;
            if(!voice.isPlaying){choice=i;break;}
            if(shotStarted[i]<oldest){oldest=shotStarted[i];choice=i;}
        }
        if(choice<0)return false;
        AudioSource src=oneShots[choice];
        if(src.isPlaying)src.Stop();
        src.transform.position=position;
        src.spatialBlend=spatial;
        src.clip=clip;src.loop=false;
        src.pitch=Variation();
        src.volume=Mathf.Clamp(volume,0f,.65f);
        shotStarted[choice]=Time.unscaledTime;
        src.Play();
        OneShotsPlayed++;
        LastOneShot=sound;
        return true;
    }

    void LateUpdate()
    {
        if(instance!=this)return;
        float now=Time.unscaledTime;
        if(now>=discoverAt)
        {
            discoverAt=now+.25f;
            Discover();
        }
        WatchPours();
        WatchJars(now);
        WatchImpacts(now);
        WatchEggs();
        WatchBowls();
        WatchService();
        // Barely audible air/ventilation bed. Existing pan/shaker/knife
        // sounds remain the dominant, untouched cooking feedback.
        DriveLoop(room,true,.075f,.10f,.12f);
    }

    void Discover()
    {
        foreach(var bottle in FindObjectsByType<LiquidPourer>(FindObjectsSortMode.None))
        {
            if(!bottle || pours.ContainsKey(bottle) || bottle.contents==null)continue;
            KitchenSound clip=bottle.contents.keepsWet?KitchenSound.WaterPour:KitchenSound.OilPour;
            pours[bottle]=CreateLoop(bottle.transform,clip);
        }
        foreach(var jar in FindObjectsByType<MixJar>(FindObjectsSortMode.None))
        {
            if(!jar||jars.ContainsKey(jar))continue;
            bool powder=jar.Ingredient==MixIngredient.Flour||jar.Ingredient==MixIngredient.Sugar;
            jars[jar]=new JarAudio{loop=powder?null:CreateLoop(jar.transform,KitchenSound.OilPour)};
        }
        missingJars.Clear();
        foreach(var pair in jars)if(!pair.Key)missingJars.Add(pair.Key);
        foreach(var key in missingJars)jars.Remove(key);
        missingPours.Clear();missingPans.Clear();missingEggs.Clear();missingBowls.Clear();
        foreach(var pair in pours)if(!pair.Key)missingPours.Add(pair.Key);
        foreach(var pair in impacts)if(!pair.Key)missingPans.Add(pair.Key);
        foreach(var pair in eggs)if(!pair.Key)missingEggs.Add(pair.Key);
        foreach(var pair in bowls)if(!pair.Key)missingBowls.Add(pair.Key);
        foreach(var key in missingPours)pours.Remove(key);
        foreach(var key in missingPans)impacts.Remove(key);
        foreach(var key in missingEggs)eggs.Remove(key);
        foreach(var key in missingBowls)bowls.Remove(key);
        if(!plate)plate=FindAnyObjectByType<Plate>();
    }

    void WatchPours()
    {
        ActivePourLoops=0;
        foreach(var pair in pours)
        {
            var bottle=pair.Key;var audio=pair.Value;
            if(!bottle || !audio)continue;
            bool pouring=bottle.isActiveAndEnabled && bottle.IsPouring && bottle.LastAccepted>.00001f;
            float amount=KitchenSfxPolicy.PourStrength(pouring,bottle.LastAccepted,bottle.gramsPerSecond,Time.deltaTime);
            if(pouring)audio.transform.position=bottle.MouthPosition;
            bool water=bottle.contents!=null && bottle.contents.keepsWet;
            DriveLoop(audio,pouring,(water?.25f:.22f)*amount,3.8f,1.75f,.91f+.10f*amount);
            if(pouring)ActivePourLoops++;
        }
    }

    void WatchJars(float now)
    {
        foreach(var pair in jars)
        {
            var jar=pair.Key;var state=pair.Value;
            if(!jar)continue;
            bool accepted=jar.isActiveAndEnabled&&jar.StreamVisible&&jar.LastAccepted>.00001f;
            if(state.loop)
                DriveLoop(state.loop,accepted,.14f,3.8f,1.8f,.94f);
            else if(accepted&&now-state.lastDryShot>.36f)
            {
                Emit(KitchenSound.Crumbs,jar.LastImpact,.12f,.20f);
                state.lastDryShot=now;
            }
        }
    }

    void WatchImpacts(float now)
    {
        foreach(var pan in Pan.All)
        {
            if(!pan)continue;
            int seq=pan.LiquidImpactSequence;
            if(!impacts.TryGetValue(pan,out ImpactState state))
            {
                // Initial authored liquid/scene spawn is not a splash sound.
                impacts[pan]=new ImpactState{sequence=seq};continue;
            }
            if(seq==state.sequence)continue;
            float strength=Mathf.Clamp01(pan.LiquidImpactIntensity);
            float sinceEvent=now-state.changed;
            state.sequence=seq;
            state.changed=now;
            // Pan VFX can announce a new pour ripple ~10 times/sec. Only
            // the actual onset and stronger discrete contacts receive an
            // accent; the continuous pour loop carries the rest.
            if(!KitchenSfxPolicy.ImpactAccent(strength,sinceEvent,now-state.lastShot))continue;
            state.lastShot=now;
            bool hot=pan.ContactTemperatureAt(pan.LiquidImpactPosition)>105f || pan.ReactionIntensity>.18f;
            Emit(hot?KitchenSound.SplashHot:KitchenSound.SplashCold,
                pan.LiquidImpactPosition,.11f+.27f*Mathf.Sqrt(strength),.25f);
        }
    }

    void WatchEggs()
    {
        foreach(var food in FoodState.All)
        {
            if(!food || !food.TryGetComponent(out EggState egg) || egg.Model==null)continue;
            EggForm form=egg.Model.Form;
            if(eggs.TryGetValue(egg,out EggForm old) && old==EggForm.Shell)
            {
                if(form==EggForm.Peeled)
                    Emit(KitchenSound.EggPeel,egg.transform.position,.30f,.22f);
                else if(form==EggForm.Fried || form==EggForm.Poached)
                    Emit(KitchenSound.EggCrack,egg.transform.position,.40f,.22f);
            }
            // Initial spawn, new halves and already cooked eggs are silent.
            eggs[egg]=form;
        }
    }

    void WatchBowls()
    {
        ActiveWhiskLoops=0;
        foreach(var bowl in EggBowl.All)
        {
            if(!bowl)continue;
            if(!bowls.TryGetValue(bowl,out BowlState state))
            {
                state=new BowlState{mass=bowl.TotalGrams,shell=bowl.DiscardedShellGrams,
                    mixing=bowl.Mixing,whisk=CreateLoop(bowl.transform,KitchenSound.Whisk)};
                bowls.Add(bowl,state);
            }
            float mass=bowl.TotalGrams,shell=bowl.DiscardedShellGrams,mixing=bowl.Mixing;
            bool accepted=KitchenSfxPolicy.AcceptedShell(mass,state.mass,shell,state.shell);
            if(accepted)Emit(KitchenSound.EggCrack,bowl.transform.position,.38f,.22f);
            // Whisk visuals can use M input, but sound is driven by actual
            // evolution of mixing progress, not an idle button press.
            bool active=KitchenSfxPolicy.MixingAdvanced(mass,state.mass,mixing,state.mixing);
            if(active)ActiveWhiskLoops++;
            DriveLoop(state.whisk,active,.22f,3.5f,1.8f,.93f+.10f*mixing);
            state.mass=mass;state.shell=shell;state.mixing=mixing;
        }
    }

    void WatchService()
    {
        if(!plate || plate.Session==null){previousPhase=null;return;}
        ServicePhase phase=plate.Session.Phase;
        if(previousPhase==ServicePhase.Cooking && phase==ServicePhase.Judged)
            Emit(KitchenSound.ServeTap,plate.transform.position,.28f,.18f);
        previousPhase=phase;
    }

    void OnDisable()
    {
        if(room){room.Stop();room.volume=0f;}
        foreach(var pair in pours)if(pair.Value){pair.Value.Stop();pair.Value.volume=0f;}
        foreach(var pair in jars)if(pair.Value.loop){pair.Value.loop.Stop();pair.Value.loop.volume=0f;}
        foreach(var pair in bowls)if(pair.Value.whisk){pair.Value.whisk.Stop();pair.Value.whisk.volume=0f;}
        foreach(var voice in oneShots)if(voice)voice.Stop();
    }

    void OnDestroy()
    {
        if(instance==this)instance=null;
        // Watcher-owned loop objects follow their ingredients but must not
        // linger if the watcher alone is destroyed.
        foreach(var pair in pours)if(pair.Value)Destroy(pair.Value.gameObject);
        foreach(var pair in jars)if(pair.Value.loop)Destroy(pair.Value.loop.gameObject);
        foreach(var pair in bowls)if(pair.Value.whisk)Destroy(pair.Value.whisk.gameObject);
    }
}
