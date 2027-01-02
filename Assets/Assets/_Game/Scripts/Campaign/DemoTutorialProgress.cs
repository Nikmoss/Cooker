using System;
using System.Collections.Generic;

namespace Cooker.Demo
{
    // Advisory, per-ticket tutorial only. The existing DemoSession and
    // real PlateResult remain the sole owners of unlocks and serving.
    public enum DemoTutorialStep
    {
        Pickup, HeatSkillet, SearFirst, FlipSear, Baste, Rest, PlateSteak,
        SeasonSteak, CutPotato, LoadBasket, FryPotato, TipBasket, ReturnBasket,
        SeasonFries, MixSauce, PlateSauce, Taste, Serve
    }

    public struct DemoTutorialObservation
    {
        public bool Picked, Heated, FirstSear, BothSeared, Basted, Rested, MainPlated;
        public bool SteakSeasoned, PotatoCut, BasketLoaded, FriesReady, BasketLifted, BasketReturned;
        public bool FriesSeasoned, SauceCombined, SauceCollected, SaucePlated, Tasted, Served;
    }

    public sealed class DemoTutorialProgress
    {
        static readonly DemoTutorialStep[][] Plans=
        {
            new[]{DemoTutorialStep.Pickup,DemoTutorialStep.HeatSkillet,DemoTutorialStep.SearFirst,
                DemoTutorialStep.FlipSear,DemoTutorialStep.Baste,DemoTutorialStep.Rest,DemoTutorialStep.PlateSteak,DemoTutorialStep.Serve},
            new[]{DemoTutorialStep.SeasonSteak,DemoTutorialStep.HeatSkillet,DemoTutorialStep.SearFirst,
                DemoTutorialStep.FlipSear,DemoTutorialStep.Baste,DemoTutorialStep.Rest,DemoTutorialStep.PlateSteak,DemoTutorialStep.Taste,DemoTutorialStep.Serve},
            new[]{DemoTutorialStep.CutPotato,DemoTutorialStep.LoadBasket,DemoTutorialStep.FryPotato,
                DemoTutorialStep.TipBasket,DemoTutorialStep.ReturnBasket,DemoTutorialStep.SeasonFries,
                DemoTutorialStep.MixSauce,DemoTutorialStep.PlateSauce,DemoTutorialStep.Taste,DemoTutorialStep.Serve}
        };
        readonly HashSet<DemoTutorialStep> observed=new();
        int automatic,review=-1;
        public int Stage {get;}
        public IReadOnlyList<DemoTutorialStep> Steps {get;}
        public int Count=>Steps.Count;
        public int Index=>Reviewing?review:automatic;
        public int AutomaticIndex=>automatic;
        public DemoTutorialStep Step=>Steps[Index];
        public bool Visible {get;private set;}=true;
        public bool Reviewing=>review>=0;
        public bool Completed {get;private set;}
        public int ObservedCount=>observed.Count;
        public DemoTutorialProgress(int stage)
        {
            if(stage<0||stage>=Plans.Length)throw new ArgumentOutOfRangeException(nameof(stage));
            Stage=stage;Steps=Array.AsReadOnly(Plans[stage]);
        }
        public bool Observed(DemoTutorialStep step)=>observed.Contains(step);
        public void ToggleVisible(){if(!Completed)Visible=!Visible;}
        public void Previous(){if(!Completed)review=Math.Max(0,Index-1);}
        public void Next()
        {
            if(Completed)return;
            int next=Index+1;
            review=next>=Count||Reviewing&&next==automatic?-1:next;
        }
        public void FollowAutomatic()=>review=-1;

        // Read all actual facts together, not just the current tip. If a
        // player prepares sauce first, cooks dry, hand-plates instead of
        // tipping, or already understands a technique, never drag them
        // backwards through steps that have been demonstrated this attempt.
        public bool Observe(DemoTutorialObservation o)
        {
            if(Completed)return false;
            if(o.Served){Completed=true;automatic=Count-1;review=-1;observed.Add(DemoTutorialStep.Serve);return true;}
            int prior=automatic;
            foreach(var step in Steps)
            {
                bool done=step switch
                {
                    DemoTutorialStep.Pickup=>o.Picked||o.Heated||o.FirstSear||o.BothSeared||o.Rested||o.MainPlated,
                    DemoTutorialStep.HeatSkillet=>o.Heated||o.FirstSear||o.BothSeared||o.Rested||o.MainPlated,
                    DemoTutorialStep.SearFirst=>o.FirstSear||o.BothSeared,
                    DemoTutorialStep.FlipSear=>o.BothSeared,
                    DemoTutorialStep.Baste=>o.Basted||o.Rested||o.MainPlated,
                    DemoTutorialStep.Rest=>o.Rested||o.MainPlated,
                    DemoTutorialStep.PlateSteak=>o.MainPlated,
                    DemoTutorialStep.SeasonSteak=>o.SteakSeasoned,
                    DemoTutorialStep.CutPotato=>o.PotatoCut||o.FriesReady||o.MainPlated,
                    DemoTutorialStep.LoadBasket=>o.BasketLoaded||o.FriesReady||o.MainPlated,
                    DemoTutorialStep.FryPotato=>o.FriesReady||o.MainPlated,
                    DemoTutorialStep.TipBasket=>o.MainPlated,
                    DemoTutorialStep.ReturnBasket=>o.BasketReturned,
                    DemoTutorialStep.SeasonFries=>o.FriesSeasoned,
                    DemoTutorialStep.MixSauce=>o.SauceCombined||o.SauceCollected||o.SaucePlated,
                    DemoTutorialStep.PlateSauce=>o.SaucePlated,
                    DemoTutorialStep.Taste=>o.Tasted,
                    _=>false
                };
                if(done)observed.Add(step);
            }
            while(automatic<Count-1&&observed.Contains(Steps[automatic]))automatic++;
            return automatic!=prior;
        }
    }
}
