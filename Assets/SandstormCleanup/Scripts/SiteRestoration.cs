using UnityEngine;
using System;
using Line=SandstormCleanup.OutpostTutorial.RadioCue;

namespace SandstormCleanup
{
    // Physical restoration comes from the original terrain heights and UV masks.
    public sealed class SiteRestoration : MonoBehaviour
    {
        public ContractSite site;
        public Line briefing,complete,withBell;
        [Tooltip("Hints at equal intervals of actual mass removed.")]
        public Line[] steps;
        public Line Ending(bool bell)=>bell && withBell!=null && withBell.audio?withBell:complete;
    }
}
