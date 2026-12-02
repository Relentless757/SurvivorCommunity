using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round KS1: the stove windows' panel (windowScStoveInfo, listed after windowCraftingQueue in workstation_scStoveGas and
    /// workstation_scStovePower, so its Update runs after the queue's in the same frame).
    ///  - Names the open stove (OpenKitchenPercent: the player's craft time there, Patches_Kitchen K3).
    ///  - An electric stove with no powered plug touching it: the window's queue is halted every frame, as vanilla's fuel logic
    ///    halts a campfire with no fuel (XUiC_CraftingQueue sets the last item crafting again in its own Update); once a plug
    ///    powers it, the queue's own Update resumes it. The block's bits are read on this machine (the plug's on bit travels with
    ///    the block), so a client's window and the server's tick agree.
    ///  - Shows what the stove runs on and its Kitchen speed: scstovepower, scstovespeed.
    /// </summary>
    [Preserve]
    public class XUiC_ScStovePanel : XUiController
    {
        private static Vector3i openPos;
        private static bool open;
        private static int openPercent;

        private XUiC_WorkstationWindowGroup group;
        private Vector3i pos;
        private BlockScStove stove;
        private bool powered = true;
        private int percent;
        private float nextRead;
        private string powerText = "", speedText = "";

        /// <summary>The Kitchen's percent at the stove whose window this machine has open (0: none open, or no Kitchen there).</summary>
        public static int OpenKitchenPercent() { return open ? openPercent : 0; }

        /// <summary>Where the open stove window's stove stands (Vector3i.zero when none).</summary>
        public static Vector3i OpenStovePos { get { return open ? openPos : Vector3i.zero; } }

        public override void OnOpen()
        {
            base.OnOpen();
            try
            {
                group = windowGroup != null ? windowGroup.Controller as XUiC_WorkstationWindowGroup : null;
                stove = null;
                TileEntityWorkstation te = group != null && group.WorkstationData != null ? group.WorkstationData.TileEntity : null;
                if (te != null)
                {
                    pos = te.ToWorldPos();
                    stove = group.workstationBlock.Block as BlockScStove;
                }
                nextRead = 0f;
                Read();
            }
            catch (Exception e)
            {
                ScLog.Once("stove-panel-open", e);
            }
        }

        public override void OnClose()
        {
            base.OnClose();
            open = false;
            openPercent = 0;
            group = null;
            stove = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (stove == null || group == null) return;
            try
            {
                nextRead -= _dt;
                if (nextRead <= 0f)
                {
                    nextRead = 0.25f;
                    if (Read()) RefreshBindings();
                }
                if (stove.UsesPower && !powered && group.craftingQueue != null && group.craftingQueue.IsCrafting())
                {
                    group.craftingQueue.HaltCrafting();
                    Patches_Kitchen.Count("ks-window-halt");
                }
            }
            catch (Exception e)
            {
                ScLog.Once("stove-panel-update", e);
            }
        }

        /// <summary>The block's bits now (power, the Kitchen level in meta2). True when a shown text changed.</summary>
        private bool Read()
        {
            if (stove == null) { open = false; return false; }
            World w = GameManager.Instance != null ? GameManager.Instance.World : null;
            if (w == null) return false;
            BlockValue bv = w.GetBlock(pos);
            if (bv.ischild || !(bv.Block is BlockScStove)) return false;
            powered = !stove.UsesPower || ScKitchen.IsPlugged(w, pos, bv);
            int level = ScKitchen.LevelOf(bv);
            percent = ScKitchen.KitchenPercent(level, ScConfig.KitchenSpeed);
            openPos = pos;
            openPercent = percent;
            open = true;
            string p = stove.UsesPower ? Localization.Get(powered ? "scStovePowerOn" : "scStovePowerOff") : Localization.Get("scStoveGasLine");
            string s = level > 0 && percent > 0 ? string.Format(Localization.Get("scStoveSpeed"), level, percent) : Localization.Get("scStoveSpeedNone");
            bool changed = p != powerText || s != speedText;
            powerText = p;
            speedText = s;
            return changed;
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scstovepower": _value = powerText ?? ""; return true;
                case "scstovespeed": _value = speedText ?? ""; return true;
                case "scstovepowercolor": _value = stove != null && stove.UsesPower && !powered ? "255,120,90,255" : "222,206,163,255"; return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }

    /// <summary>
    /// Round KS1: a gas stove's fuel grid - vanilla's (the on/off button, burn time, the window group finds it by type) with
    /// only the stove's fuel (BlockScStove.Fuel: gas cans) let in. Shift-click (AddItem) refuses anything else, so the item
    /// goes on to the next place vanilla tries; a drag is refused by the slot (XUiC_ScStoveFuelSlot). A safety net returns any
    /// other item that still lands in it (a mod's own path) to the player.
    /// </summary>
    [Preserve]
    public class XUiC_ScStoveFuelGrid : XUiC_WorkstationFuelGrid
    {
        /// <summary>The open window's stove (null when it is not an SC stove: then nothing is filtered).</summary>
        internal BlockScStove Stove()
        {
            XUiC_WorkstationWindowGroup g = windowGroup != null ? windowGroup.Controller as XUiC_WorkstationWindowGroup : null;
            return g != null ? g.workstationBlock.Block as BlockScStove : null;
        }

        internal bool Allows(ItemStack s)
        {
            if (s == null || s.IsEmpty()) return true;
            BlockScStove st = Stove();
            return st == null || st.AllowsFuel(s.itemValue);
        }

        public override bool AddItem(ItemClass _itemClass, ItemStack _itemStack)
        {
            if (!Allows(_itemStack))
            {
                Patches_Kitchen.Count("ks-fuel-refused");
                return false;
            }
            return base.AddItem(_itemClass, _itemStack);
        }

        public override void HandleSlotChangedEvent(int slotNumber, ItemStack stack)
        {
            if (stack != null && !stack.IsEmpty() && !Allows(stack))
            {
                try
                {
                    ItemStack back = stack.Clone();
                    if (itemControllers != null && slotNumber >= 0 && slotNumber < itemControllers.Length) itemControllers[slotNumber].ItemStack = ItemStack.Empty.Clone();
                    EntityPlayerLocal lp = xui != null && xui.playerUI != null ? xui.playerUI.entityPlayer : null;
                    if (lp != null) ScItemTx.GiveToLocal(lp, new List<ItemStack> { back });
                    ScCommunity.TellKey(lp, "scStoveGasOnly", "ui_denied");
                    Patches_Kitchen.Count("ks-fuel-returned");
                    stack = ItemStack.Empty.Clone();
                }
                catch (Exception e)
                {
                    ScLog.Once("stove-fuel-return", e);
                }
            }
            base.HandleSlotChangedEvent(slotNumber, stack);
        }
    }

    /// <summary>Round KS1: a gas stove's fuel slot - a drag (or dropping one) of anything but the stove's fuel is refused with a line.</summary>
    [Preserve]
    public class XUiC_ScStoveFuelSlot : XUiC_ItemStack
    {
        private XUiC_ScStoveFuelGrid Grid()
        {
            for (XUiController c = Parent; c != null; c = c.Parent)
            {
                XUiC_ScStoveFuelGrid g = c as XUiC_ScStoveFuelGrid;
                if (g != null) return g;
            }
            return null;
        }

        private bool Allows(ItemStack s)
        {
            XUiC_ScStoveFuelGrid g = Grid();
            return g == null || g.Allows(s);
        }

        private void Refuse()
        {
            EntityPlayerLocal lp = xui != null && xui.playerUI != null ? xui.playerUI.entityPlayer : null;
            if (lp != null) ScCommunity.TellKey(lp, "scStoveGasOnly", "ui_denied");
            Patches_Kitchen.Count("ks-fuel-refused");
        }

        public override bool CanSwap(ItemStack _stack)
        {
            if (!Allows(_stack))
            {
                Refuse();
                return false;
            }
            return base.CanSwap(_stack);
        }

        public override void HandleDropOne()
        {
            ItemStack cur = xui != null && xui.DragAndDropWindow != null ? xui.DragAndDropWindow.CurrentStack : null;
            if (cur != null && !Allows(cur))
            {
                Refuse();
                return;
            }
            base.HandleDropOne();
        }
    }
}
