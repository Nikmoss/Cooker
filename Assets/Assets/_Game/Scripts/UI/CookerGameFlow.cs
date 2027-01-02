using UnityEngine;
using UnityEngine.SceneManagement;
using Cooker.Demo;

// Session-wide choice, not a save file. A Kitchen scene reload keeps the
// selected mode; directly playing Kitchen in the editor starts Campaign.
public static class CookerGameFlow
{
    public const string MainMenuScene = "MainMenu";
    public const string KitchenScene = "Kitchen";
    public static bool IsFreeCooking { get; private set; }
    public static bool IsTasteChallenge { get; private set; }
    public static DemoSession Demo { get; private set; }
    public static bool IsDemo => Demo!=null;
    public static bool DemoUnlockCuePending { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlayStart() => EnterMenu();

    public static void EnterMenu() { IsFreeCooking=false; IsTasteChallenge=false; Demo=null; DemoUnlockCuePending=false; }

    public static void StartCampaign()
    {
        EnterMenu();
        SceneManager.LoadScene(KitchenScene);
    }

    public static void StartFreeCooking()
    {
        EnterMenu();
        IsFreeCooking = true;
        SceneManager.LoadScene(KitchenScene);
    }

    public static void StartTasteChallenge()
    {
        EnterMenu(); IsTasteChallenge=true;
        SceneManager.LoadScene(KitchenScene);
    }

    public static void StartDemo()
    {
        EnterMenu(); Plate.ClearContinuation();
        Demo=new DemoSession();
        SceneManager.LoadScene(KitchenScene);
    }

    public static void ReturnToMenu()
    {
        EnterMenu();
        SceneManager.LoadScene(MainMenuScene);
    }
}
