using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(Grabbable), typeof(Collider))]
public class LiquidPourer : MonoBehaviour
{
    public static readonly List<LiquidPourer> All=new();
    public LiquidData contents;
    [Min(0f)] public float remainingGrams = 500f;
    MixBatch batch;
    float lastSyncedGrams;
    public MixBatch Batch{get{EnsureBatch();return batch;}}
    [Min(1f)] public float gramsPerSecond = 80f;

    Collider bottleCollider;
    Transform compensation, tilt;
    Vector3 mouthLocal;
    GameObject streamObject;
    MeshRenderer streamRenderer;
    Mesh streamMesh;
    Material streamMaterial;
    VesselReceiver receiver;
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
    public Vector3 VisualImpact { get; private set; }
    public float LastAccepted => lastAccepted;
    public Mesh StreamMesh => streamMesh;

    void OnEnable()=>All.Add(this);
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
        batch=null;EnsureBatch();
        if (data != null && data.material != null)
            GetComponent<Renderer>().sharedMaterial = data.material;
        SetStreamMaterial();
    }

    MixIngredient NativeIngredient=>contents&&contents.liquidName=="Water"?MixIngredient.Water:
        contents&&contents.liquidName=="Butter"?MixIngredient.Butter:MixIngredient.Oil;
    void EnsureBatch()
    {
        if(batch!=null)
        {
            // Keep the original public authored/fixture amount compatible,
            // without replacing a genuinely mixed batch on runtime transfer.
            if(Mathf.Abs(remainingGrams-lastSyncedGrams)<.001f||!batch.ExtraFlavor.IsEmpty||
                (batch.Mass>.001f&&!batch.Only(NativeIngredient)))return;
        }
        batch=new MixBatch(Mathf.Max(500f,remainingGrams));
        if(contents)batch.Add(NativeIngredient,remainingGrams);
        lastSyncedGrams=remainingGrams;
    }
    void SyncRemaining(){remainingGrams=lastSyncedGrams=batch.Mass;}
    public bool CanReceiveAt(Vector3 point)
    {
        if(!bottleCollider||!bottleCollider.enabled||Vector3.Dot(transform.up,Vector3.up)<.9f)return false;
        Vector3 d=point-transform.position;
        // Bottle neck has a real narrow opening instead of accepting through the body.
        return d.x*d.x+d.z*d.z<.028f*.028f&&point.y>=bottleCollider.bounds.max.y&&d.y<1.10f;
    }
    public float ReceiveBatch(MixBatch offered,float requested)
    {
        float accepted=Batch.Receive(offered,requested);
        SyncRemaining();return accepted;
    }
    public MixBatch PreviewBatch(float requested)=>Batch.Preview(requested);
    public MixBatch ExtractBatch(float requested)
    {
        var part=Batch.Take(requested);SyncRemaining();return part;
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
            receiver=null;
            if (tilt) tilt.localRotation = Quaternion.identity;
            HideStream();
            return;
        }
        receiver=VesselTransfer.Find(transform.position,this,false);
        bool wantsPour=receiver!=null&&Batch.Mass>.001f&&
            Keyboard.current!=null&&Keyboard.current.spaceKey.isPressed;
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
            Vector3 toward = receiver.Center-transform.position;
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
            float sideways=receiver.IsPan?.97f:Mathf.Lerp(.12f,.91f,Mathf.Clamp01(offset/.10f));
            float downward=receiver.IsPan?.26f:Mathf.Sqrt(1f-sideways*sideways);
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
        if (!TryResolveImpact(receiver,origin,velocity,out Vector3 impact,out float duration))
        {
            blockedReason="Aim at the open vessel";
            HideStream();
            return;
        }
        // The narrow stream into a mixing bowl is deliberately metered;
        // the existing pan flow remains unchanged.
        float rate=!receiver.IsPan&&Batch.Only(MixIngredient.Oil)?Mathf.Min(gramsPerSecond,24f):gramsPerSecond;
        float requested=Mathf.Min(Batch.Mass,rate*Time.deltaTime);
        var style=MixJarStreamVisual.Appearance.From(Batch);
        lastAccepted=VesselTransfer.Pour(Batch,receiver,requested,impact);
        SyncRemaining();
        if (lastAccepted <= 0f)
        {
            HideStream();
            return;
        }
        LastImpact = impact;
        // A validated bowl entry crosses its rim and continues downward
        // inside that same opening. Do not change the accepted XZ, native
        // pan impact, collision checks or authoritative transfer.
        VisualImpact=impact;
        if(receiver.Owner is MixBowl||receiver.Owner is EggBowl||receiver.Owner is Pan&&receiver.Owner.GetComponent<PanMixture>())
            VisualImpact=new Vector3(impact.x,Mathf.Min(impact.y,receiver.ContentsY(impact)),impact.z);
        if(streamMaterial)EggVisual.Paint(streamMaterial,style.Color,style.Smooth,style.Alpha);
        if (streamMaterial) BuildStream(origin, velocity, duration, impact,
                                         Mathf.Sqrt(Mathf.Clamp01(lastAccepted/Mathf.Max(.000001f,rate*Time.deltaTime))),VisualImpact);
        else HideStream();
    }

    bool TryResolveImpact(VesselReceiver target,Vector3 origin,Vector3 velocity,out Vector3 impact,out float duration)
    {
        impact=origin;duration=0f;
        float y=target.SurfaceY(origin);
        for(int i=0;i<3;i++)
        {
            if(!PourTrajectory.TryLand(origin,velocity,y,out impact,out duration))return false;
            y=target.SurfaceY(impact);
        }
        // The trajectory lands at the receiver's rim/surface, while the
        // acceptance aperture checks a point slightly above it.
        Vector3 probe=impact;probe.y+=.045f;
        if(!target.CanReceiveAt(probe))return false;
        int obstacles=Physics.OverlapSphereNonAlloc(origin,.002f,mouthObstacles,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for(int i=0;i<obstacles;i++)if(mouthObstacles[i]&&mouthObstacles[i]!=bottleCollider)return false;
        Vector3 previous=origin;
        for(int i=1;i<=ArcSteps;i++)
        {
            float t=duration*i/ArcSteps;
            Vector3 next=i==ArcSteps?impact:PourTrajectory.Position(origin,velocity,t);
            if(Physics.Linecast(previous,next,out RaycastHit hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(!target.AllowsHit(hit.collider))return false;
                Vector3 horizontal=hit.point;horizontal.y=target.SurfaceY(hit.point)+.045f;
                if(!target.CanReceiveAt(horizontal))return false;
                float segment=Vector3.Distance(previous,next);
                float fraction=segment>.000001f?Mathf.Clamp01(hit.distance/segment):0f;
                duration=duration*(i-1+fraction)/ArcSteps;impact=hit.point;return duration>.001f;
            }
            previous=next;
        }
        return true;
    }

    // Public fixtures and integration use the same accepted-mass contract.
    public float PourInto(MixBowl bowl,float requestedGrams)
    {
        float accepted=bowl?VesselTransfer.Pour(Batch,new VesselReceiver(bowl),requestedGrams,transform.position):0;
        SyncRemaining();return accepted;
    }
    public float PourInto(Pan pan,float requestedGrams)
    {
        float accepted=pan?VesselTransfer.Pour(Batch,new VesselReceiver(pan),requestedGrams,transform.position):0;
        SyncRemaining();return accepted;
    }

    void BuildStream(Vector3 origin,Vector3 velocity,float duration,Vector3 impact,float strength,Vector3 contentsImpact)
    {
        vertices.Clear(); normals.Clear(); uv.Clear(); indices.Clear();
        bool beyondRim=(contentsImpact-impact).sqrMagnitude>.000001f;
        int totalSteps=ArcSteps+(beyondRim?2:0);
        for (int i=0;i<=totalSteps;i++)
        {
            float f = Mathf.Min(1f,i/(float)ArcSteps), t = f*duration;
            Vector3 center = i>=ArcSteps ? Vector3.Lerp(impact,contentsImpact,(i-ArcSteps)*.5f) : PourTrajectory.Position(origin,velocity,t);
            Vector3 tangent = i>ArcSteps?Vector3.down:(velocity+Vector3.down*PourTrajectory.Gravity*t).normalized;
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
        for (int i=0;i<totalSteps;i++)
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
        All.Remove(this);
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
        if (!ServiceSession.KitchenHudVisible) return;
        if(!IsHeld)return;
        string action=receiver==null?"Move above any open vessel":
            Batch.Mass<=.001f?"Empty":blockedReason??(lastAccepted>0f?$"Pouring into {receiver.Name}":$"Hold SPACE over {receiver.Name}");
        GUI.Label(new Rect(Screen.width-340,10,330,26),
            $"{VesselTransfer.Describe(Batch)}: {Batch.Mass:0}g | {action}");
    }
}
