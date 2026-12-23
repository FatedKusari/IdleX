using System;
using System.Collections.Generic;
using IdleX.Features;
using IdleX.OfflineLog;
using IdleX.Patches;
using IdleX.Supplies;
using UnityEngine;

namespace IdleX.Menu
{
    public class PackMenuBehaviour : MonoBehaviour
    {
        public PackMenuBehaviour(IntPtr pointer) : base(pointer) { }

        private sealed class Deferred
        {
            public int Frames;
            public Action Action;
        }

        private static readonly List<Deferred> Pending = new List<Deferred>();

        public static void Defer(int frames, Action action)
        {
            Pending.Add(new Deferred { Frames = Math.Max(1, frames), Action = action });
        }

        private static void RunPending()
        {
            if (Pending.Count == 0) return;

            var due = new List<Deferred>();
            foreach (var item in Pending)
                if (--item.Frames <= 0) due.Add(item);

            foreach (var item in due)
            {
                Pending.Remove(item);
                try { item.Action(); }
                catch (Exception e) { Plugin.Logger.LogWarning("Deferred action failed: " + e.Message); }
            }
        }

        public void Update()
        {
            RunPending();
            AccountValue.Tick();
            OfflineProfileButton.Tick();
            IdleX.Loadouts.LoadoutButtons.Tick();
            ProfileSearch.Tick();
            InventoryButton.Tick();
            IdleX.Inventory.SlotNumbers.Tick();
            IdleX.Inventory.MultiSelectCounter.Tick();
            IdleXPanel.TickInput();
            PageBackgrounds.Tick();
            UiSkin.Tick();
        }
    }
}
