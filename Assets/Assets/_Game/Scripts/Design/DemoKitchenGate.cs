using Cooker.Demo;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

// Scene-specific ownership adapter for the existing Kitchen. Native supply
// factories separately consult the same cumulative mask before spawning.
// Non-demo scene and all unlocked physical proxy geometry remain unchanged.
public static class DemoKitchenGate
{
    static DemoSession Demo=>CookerGameFlow.Demo;
    public static bool Allows(DemoUnlock flags)=>Demo==null||Demo.Stage.Allows(flags);

    // Called from Plate.Awake before any Start-based supply factory.
    public static void Apply()
    {
        if(Demo==null)return;
        bool prep=Allows(DemoUnlock.PrepCounter),potato=Allows(DemoUnlock.PotatoSupply),seasoning=Allows(DemoUnlock.BasicSeasoning);
        foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            string name=root.name;
            bool hide=name=="Pot" || (!potato&&(name=="Fryer"||name=="Potato"))
                || (!seasoning&&(name=="Salt"||name=="Pepper"))
                || (!prep&&(name.StartsWith("Right prep ")||name=="Chicken timber prep board"))
                // These unrelated end-game ingredients are never part of
                // the three-stage demo. Their GameObjects (not only renderers)
                // and all physical support/collider/registry ownership are off.
                || name=="Chicken breast"||name=="Salmon portion"||name=="Carrot"||name=="Onion"
                || name=="Salmon timber prep board"||name=="Vegetable timber prep board";
            if(hide)root.SetActive(false);
            if(name=="KitchenEnvironment")
            {
                foreach(var child in root.GetComponentsInChildren<Transform>(true))
                    if(child.name=="J - pot hob" || (!potato&&(child.name=="K - fryer hob"||child.name=="Potato prep board")))
                        child.gameObject.SetActive(false);
            }
        }
        foreach(var cutter in Object.FindObjectsByType<Cutter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            cutter.enabled=potato;
        // First counter view is closer; later scene reloads restore the
        // normal right-prep and then the tested full worktop camera.
        if(!prep&&Camera.main)Camera.main.transform.position=new Vector3(0f,1.76f,-.99f);
    }

    public static bool TransitionBlocked
    {
        get
        {
            var grab=Object.FindAnyObjectByType<GrabController>();
            return (grab&&grab.Holding)||FoodState.All.Any(f=>f&&FoodDropPhysics.Moving(f));
        }
    }
}
