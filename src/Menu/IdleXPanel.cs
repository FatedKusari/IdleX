using System;
using System.Collections.Generic;
using System.Diagnostics;
using IdleX.Features;
using IdleX.Inventory;
using IdleX.InventoryLayout;
using IdleX.Trades;
using IdleX.OfflineLog;
using IdleX.Loadouts;
using IdleX.Packs;
using IdleX.Patches;
using IdleX.Supplies;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Lean.Gui;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.ProceduralImage;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    /// <summary>
    /// The page behind the "IdleX" settings tab: the gold "Inspired by" box (Resource Packs, Character Worth) and a few tight
    /// cards (Tools, Inventory, Warnings) made of one-line rows: [switch] name (?) ... [Open]. Longer explanations live behind
    /// a small "?" that shows a tooltip.
    /// Everything is driven by layout groups, so nothing is hand-placed. To add a feature, add another section in Build().
    ///
    /// Widgets: the on/off switch is a clone of the game's own LeanToggle; the dropdown is our own
    /// (a button that expands a list in place, so it can't be clipped by the scroll area).
    /// </summary>
    internal static class IdleXPanel
    {
        // Colours sampled from / matching the game's settings.
        private static readonly Color SectionColor = new Color(0.046f, 0.1575f, 0.2075f, 1f);
        // the thin gold line round the features that are inspired by Idle Plus, to set them apart from the mod's own
        private static readonly Color InspiredBorderColor = new Color(0.80f, 0.64f, 0.28f, 0.75f);
        private const float InspiredBorderWidth = 2f;
        private static readonly Color ButtonColor = new Color(0.133f, 0.569f, 0.482f, 1f);
        private static readonly Color OptionColor = new Color(0.10f, 0.45f, 0.38f, 1f);
        private static readonly Color AccentColor = new Color(0.18f, 0.83f, 0.67f, 1f);
        private static readonly Color DisabledColor = new Color(0.16f, 0.27f, 0.30f, 1f);
        private static readonly Color MutedColor = new Color(0.72f, 0.84f, 0.84f, 1f);
        private static readonly Color HelpColor = new Color(0.20f, 0.36f, 0.41f, 1f);
        private static readonly Color TooltipColor = new Color(0.02f, 0.09f, 0.12f, 0.98f);

        // Text sizes / control heights (kept small so the boxes stay tidy).
        private const float TitleSize = 22f;
        private const float BodySize = 18f;
        private const float SmallSize = 14f;
        private const float ButtonSize = 18f;
        private const float OptionSize = 17f;

        private const float ControlHeight = 36f;
        private const float OptionHeight = 32f;
        private const float SmallButtonHeight = 32f;
        private const float TooltipWidth = 340f;

        // The tight cards (Tools / Inventory / Warnings). The gold box keeps the sizes above.
        private const float CompactRowHeight = 26f;
        private const float CompactButtonHeight = 26f;
        private const float CompactTitleSize = 19f;
        private const float OpenWidth = 64f;

        private static TMP_FontAsset _font;
        private static GameObject _toggleTemplate;
        private static bool _syncing;

        private static RectTransform _root;
        private static GameObject _tooltip;
        private static TextMeshProUGUI _tooltipText;

        private static DropdownControl _packDropdown;
        private static DropdownControl _priceDropdown;
        private static TextMeshProUGUI _packStatus;
        private static Graphic _loadoutsOpen;
        private static Graphic _suppliesOpen;
        private static Graphic _afterSlotField;
        private static TextMeshProUGUI _afterSlotValue;   // the label inside the field
        private static bool _slotTyping;
        private static string _slotBuffer = "";
        private static TextMeshProUGUI _afterSlotLabel;
        private static Graphic _layoutOpen;
        private static readonly List<ToggleControl> Toggles = new List<ToggleControl>();

        public static bool IsBuilt => _packDropdown != null && _packDropdown.List != null;

        public static void Build(GameObject root, TMP_FontAsset font, GameObject toggleTemplate)
        {
            _font = font;
            _toggleTemplate = toggleTemplate;
            _root = root.GetComponent<RectTransform>();
            Toggles.Clear();

            // Build() can run again for the same object - start clean.
            for (var i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            var content = BuildScrollArea(root);

            // Two columns of boxes, like the General tab. Add new features as another box in either column.
            var columns = NewUI("Columns", content);
            var columnsLayout = columns.AddComponent<HorizontalLayoutGroup>();
            columnsLayout.spacing = 12f;
            columnsLayout.childAlignment = TextAnchor.UpperLeft;
            columnsLayout.childControlWidth = true;
            columnsLayout.childControlHeight = true;
            columnsLayout.childForceExpandWidth = true;
            columnsLayout.childForceExpandHeight = false;

            var left = AddColumn(columns.transform);
            var right = AddColumn(columns.transform);

            // One box for the two features inspired by Idle Plus (so there is only one credit line).
            var idlePlus = AddSection(left, null, true, null);
            AddHeading(idlePlus, "Resource Packs", HelpResourcePacks);
            BuildResourcePacksSection(idlePlus);
            AddDivider(idlePlus);
            AddHeading(idlePlus, "Character Worth", HelpAccountWorth);
            BuildAccountValueSection(idlePlus);

            // Then three tight cards: the tools (each with its switch and an Open button), the inventory options, the warnings.
            BuildWarningSection(AddSection(left, "Warnings", false, HelpWarnings, true));

            BuildToolsSection(AddSection(right, "Tools", false, null, true));
            BuildInventorySection(AddSection(right, "Inventory", false, HelpInventoryLayout, true));

            BuildTooltip(root.transform); // last, so it draws above everything else

            AssetList.EnsureExists(); // game data is loaded by the time the settings are opened

            Refresh();
        }

        /// <summary>Re-reads the pack list and the setting states.</summary>
        public static void Refresh()
        {
            RefreshPackDropdown();

            if (_priceDropdown != null) _priceDropdown.SetSelected((int)Plugin.AccountValueSource.Value);
            foreach (var toggle in Toggles) toggle.Sync();

            UpdateSlotField();
            if (_afterSlotLabel != null) _afterSlotLabel.text = SlotLabel();
            if (_offlineOpen != null) _offlineOpen.color = Plugin.OfflineLogEnabled.Value ? ButtonColor : DisabledColor;
            if (_layoutOpen != null) _layoutOpen.color = LayoutFeature.Enabled ? ButtonColor : DisabledColor;
            if (_loadoutsOpen != null) _loadoutsOpen.color = Plugin.LoadoutsEnabled.Value ? ButtonColor : DisabledColor;
            if (_suppliesOpen != null) _suppliesOpen.color = SuppliesFeature.Enabled ? ButtonColor : DisabledColor;
        }

        // ---- help texts (shown in the "?" tooltips) -----------------------------------------------

        private static string HelpResourcePacks() =>
            "Replaces item, enemy, background and badge icons with the ones from a pack. Packs are folders or .zip files " +
            "in the packs folder.\n\n" +
            "Reload: re-read the packs folder.\n" +
            "Folder: open the packs folder.\n" +
            "Asset list: write " + AssetList.FileName + " there - every item, enemy, background and badge name a pack can " +
            "replace, and where each file goes.\n\n" +
            "Show internal item names: item names in the game show the internal name." +
            "Some assets will update live, reopening game still advised.";

        private static string HelpProfileSearch() =>
            "Adds a Profile button (opens your own profile) and a search box next to \"User info\" on your profile page.\n\n" +
            "Type a player's name and press Enter to open their profile.";

        private static string HelpAccountWorth() =>
            "Shows the total value of your character under \"Offline progress hours\" on your profile: held gold, inventory and the items you are wearing.\n\n" +
            "Game sell price: what the game pays you.\n" +
            "Player market price: the price the game shows on the market (items without one use the game price).";

        private static string HelpLoadouts() =>
            "View, copy, share and equip loadouts. The Loadouts buttons (profile page, the loadouts windows, a player's profile) " +
            "and the Open button show the panel. When off, they do nothing.";

        private static string HelpLayoutTool() =>
            "Copy your inventory layout as a code, paste one, edit it in a grid and apply it with ordinary slot swaps. " +
            "The Layout button next to Space in the inventory (or Open here) shows it. When off, they do nothing.";

        private static string HelpInventoryLayout() =>
            "<b>Show slot numbers</b>\nNumbers every inventory slot.\n\n" +
            "<b>Multi-select send counter</b>\nShows how many of 20 items you've picked to send.\n\n" +
            "<b>New items after slot</b>\nNew items land after your chosen slot, so your layout stays tidy. Set per character.";

        private static string HelpSupplies() =>
            "Lists the food you can eat to heal, all the potions you own (bag + potion storage) and your active potions. Use the \"Show food/potions\" button next to " +
            "\"Space\" on the inventory page, or the Open button here. When off, the button and panel do nothing.";

        // ---- sections ---------------------------------------------------------------------------

        private static void BuildResourcePacksSection(Transform section)
        {
            var packRow = AddRow(section);
            AddRowLabel(packRow, "Pack");
            _packDropdown = AddDropdown(packRow, index =>
            {
                var pack = index <= 0 || index > PackManager.Packs.Count ? null : PackManager.Packs[index - 1];
                PackManager.Select(pack);
                SetPackStatus(pack == null ? "Resource pack turned off." : "Reopen screens to see the change.");
            });

            var buttons = AddRow(section);
            AddFlexButton(buttons, "Reload", () =>
            {
                PackManager.Rescan();
                GameBackgroundManagerPatch.Apply(true);
                InlineBadgeSprites.Apply(true);
                RefreshPackDropdown();
                SetPackStatus($"Found {PackManager.Packs.Count} pack(s).");
            });
            AddFlexButton(buttons, "Folder", () => OpenPath(PackManager.PacksFolder));
            AddFlexButton(buttons, "Asset list", () =>
            {
                try
                {
                    OpenPath(AssetList.Export());
                    SetPackStatus("Saved " + AssetList.FileName + " in the packs folder.");
                }
                catch (Exception e)
                {
                    SetPackStatus("Couldn't write the asset list: " + e.Message);
                }
            });

            AddToggle(section, "Show internal item names",
                () => Plugin.InternalItemNames.Value,
                value => Plugin.InternalItemNames.Value = value);

            _packStatus = AddText(section, "", SmallSize, MutedColor);
            SetPackStatus("");
        }

        /// <summary>Opens a file or folder with the system's default program.</summary>
        private static void OpenPath(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception e)
            {
                SetPackStatus("Couldn't open it: " + e.Message);
            }
        }

        private static void BuildAccountValueSection(Transform section)
        {
            AddToggle(section, "Show on profile",
                () => Plugin.AccountValueEnabled.Value,
                value =>
                {
                    Plugin.AccountValueEnabled.Value = value;
                    AccountValue.Refresh();
                });

            var priceRow = AddRow(section);
            AddRowLabel(priceRow, "Price");
            _priceDropdown = AddDropdown(priceRow, index =>
            {
                Plugin.AccountValueSource.Value = index == 1 ? PriceSource.PlayerMarket : PriceSource.GameSellPrice;
                AccountValue.Refresh();
            });
            _priceDropdown.SetItems(new[] { "Game sell price", "Player market price" },
                (int)Plugin.AccountValueSource.Value);
        }

        private static Graphic _offlineOpen;

        /// <summary>The features that have a window or a profile addition: [switch] name (?) ... [Open].</summary>
        private static void BuildToolsSection(Transform section)
        {
            AddToggle(section, "Renamed player marker (*)",
                () => Plugin.RenameMarkerEnabled.Value,
                value => Plugin.RenameMarkerEnabled.Value = value,
                () => "Shows in chat if a player has been renamed. Hover to see previous names.", true);

            AddToggle(section, "Player trades",
                () => Plugin.TradesEnabled.Value,
                value => { Plugin.TradesEnabled.Value = value; Refresh(); },
                HelpTrades, true);

            var offline = AddToggle(section, "Offline history",
                () => Plugin.OfflineLogEnabled.Value,
                value => { Plugin.OfflineLogEnabled.Value = value; Refresh(); },
                HelpOffline, true);
            _offlineOpen = AddSmallButton(offline, "Open", OpenWidth, () =>
            {
                if (Plugin.OfflineLogEnabled.Value) OfflineWindow.Toggle();
            }, true);

            var supplies = AddToggle(section, "Supplies",
                () => SuppliesFeature.Enabled,
                value =>
                {
                    SuppliesFeature.EnabledEntry.Value = value;
                    InventoryButton.Refresh();
                    Refresh();
                },
                HelpSupplies, true);
            _suppliesOpen = AddSmallButton(supplies, "Open", OpenWidth, () =>
            {
                if (SuppliesFeature.Enabled) SuppliesWindow.Toggle();
            }, true);

            var loadouts = AddToggle(section, "Loadouts",
                () => Plugin.LoadoutsEnabled.Value,
                value =>
                {
                    Plugin.LoadoutsEnabled.Value = value;
                    Refresh();
                },
                HelpLoadouts, true);
            _loadoutsOpen = AddSmallButton(loadouts, "Open", OpenWidth, () =>
            {
                if (Plugin.LoadoutsEnabled.Value) LoadoutWindow.OpenPanel();
            }, true);

            var layout = AddToggle(section, "Layout tool",
                () => LayoutFeature.Enabled,
                value =>
                {
                    LayoutFeature.EnabledEntry.Value = value;
                    Refresh();
                },
                HelpLayoutTool, true);
            _layoutOpen = AddSmallButton(layout, "Open", OpenWidth, () =>
            {
                if (LayoutFeature.Enabled) LayoutWindow.Toggle();
            }, true);

            AddToggle(section, "Profile search",
                () => Plugin.ProfileSearchEnabled.Value,
                value => Plugin.ProfileSearchEnabled.Value = value,
                HelpProfileSearch, true);
        }

        private static string HelpWarnings() =>
            "Shows a warning when you are about to get rid of your last item, or everything you have of it. In the item popup " +
            "you get from your inventory (sell / send to a player / sacrifice).";

        private static void BuildWarningSection(Transform section)
        {
            AddToggle(section, "Show last item warnings",
                () => Plugin.StackWarningsEnabled.Value,
                value => Plugin.StackWarningsEnabled.Value = value, null, true);

            AddToggle(section, "Market: Sell all but 1 button",
                () => Plugin.SellAllButOneEnabled.Value,
                value => Plugin.SellAllButOneEnabled.Value = value, null, true);
        }


        private static string HelpOffline() =>
            "Keeps a history of what the offline progress popup tells you each time you log in after being away: " +
            "what you were doing, the XP and levels you gained in skills, combat and with your pet, the loot you received, " +
            "and what was used up (materials, food). Open it here or with the Offline History button next to " +
            "the Skills title on your profile. Pick a day, or Total for everything; the tabs narrow it to Skilling, Combat or Pets.\n\n" +
            "The history is saved per character and starts from your next login after being offline.";

        private static string HelpTrades() =>
            "Keeps a log of the items you send to and receive from other players: what, who, and when. " +
            "View it in the Trade history tab of your Collection box. It has All / Sent / Received filters and a player name search.\n\n" +
            "Sent items are logged when the server confirms them. Received items are logged when you claim them from your Collection box; " +
            "anything still waiting there isn't listed.";

        private static string SlotLabel()
        {
            var character = CharacterSlots.CurrentCharacter();
            return character == null ? "Slot" : "Slot (" + character + ")";
        }

        private static void BuildInventorySection(Transform section)
        {
            // Slot numbers drawn on the inventory slots
            AddToggle(section, "Show slot numbers",
                () => Plugin.ShowSlotNumbers.Value,
                value => Plugin.ShowSlotNumbers.Value = value, null, true);

            // Counter on the Multi-select "Send to player" button
            AddToggle(section, "Multi-select send counter",
                () => Plugin.MultiSelectCounterEnabled.Value,
                value => Plugin.MultiSelectCounterEnabled.Value = value, null, true);

            // New items go after a slot (remembered per character)
            AddToggle(section, "New items after slot",
                () => Plugin.KeepInventoryLayout.Value,
                value => Plugin.KeepInventoryLayout.Value = value, null, true);

            var row = AddRow(section);
            _afterSlotLabel = AddRowLabel(row, SlotLabel(), CompactRowHeight);
            var spacer = NewUI("Spacer", row);
            GetOrAdd<LayoutElement>(spacer).flexibleWidth = 1f;

            AddSmallButton(row, "-10", 54f, () => ChangeAfterSlot(-10), true, 4f);
            AddSmallButton(row, "-1", 46f, () => ChangeAfterSlot(-1), true, 4f);
            // The number is a field: click it and type (digits, Backspace, Enter or Esc to finish), or use the buttons.
            _slotTyping = false;
            _afterSlotField = AddSmallButton(row, NewItemPlacement.AfterSlot.ToString(), 60f, () =>
            {
                _slotTyping = !_slotTyping;
                _slotBuffer = _slotTyping ? NewItemPlacement.AfterSlot.ToString() : "";
                UpdateSlotField();
            }, true, 4f);
            _afterSlotValue = _afterSlotField.GetComponentInChildren<TextMeshProUGUI>();
            AddSmallButton(row, "+1", 46f, () => ChangeAfterSlot(1), true, 4f);
            AddSmallButton(row, "+10", 54f, () => ChangeAfterSlot(10), true, 4f);
        }

        private static void ChangeAfterSlot(int delta)
        {
            var value = Mathf.Clamp(NewItemPlacement.AfterSlot + delta, 0, NewItemPlacement.MaxSlotSetting);
            CharacterSlots.Set(CharacterSlots.CurrentCharacter(), value);
            _slotTyping = false;
            UpdateSlotField();
            if (_afterSlotLabel != null) _afterSlotLabel.text = SlotLabel();
        }

        /// <summary>Shows the stored number, or what is being typed (with a blinking caret) while the field is active.</summary>
        private static void UpdateSlotField()
        {
            if (_afterSlotValue == null) return;
            var shown = _slotTyping
                ? _slotBuffer + (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0 ? "|" : " ")
                : NewItemPlacement.AfterSlot.ToString();
            if (_afterSlotValue.text != shown) _afterSlotValue.text = shown;
            if (_afterSlotField != null) _afterSlotField.color = _slotTyping ? AccentColor : ButtonColor;
            _afterSlotValue.color = _slotTyping ? new Color32(8, 38, 46, 255) : Color.white;
        }

        /// <summary>Called every frame (PackMenuBehaviour): reads the keyboard while the slot number field is active.</summary>
        internal static void TickInput()
        {
            if (_afterSlotValue == null) return;                       // destroyed or never built
            if (!_afterSlotValue.gameObject.activeInHierarchy) { _slotTyping = false; return; }   // settings page closed

            if (_slotTyping)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    _slotTyping = false;
                }
                else
                {
                    var typed = Input.inputString;
                    if (!string.IsNullOrEmpty(typed))
                    {
                        var changed = false;
                        foreach (var ch in typed)
                        {
                            if (ch == '\b') { if (_slotBuffer.Length > 0) { _slotBuffer = _slotBuffer.Substring(0, _slotBuffer.Length - 1); changed = true; } }
                            else if (ch == '\n' || ch == '\r') _slotTyping = false;
                            else if (ch >= '0' && ch <= '9' && _slotBuffer.Length < 3) { _slotBuffer += ch; changed = true; }
                        }

                        // applied as you type; an empty box leaves the saved number alone until you type a digit
                        if (changed && _slotBuffer.Length > 0 && int.TryParse(_slotBuffer, out var value))
                            CharacterSlots.Set(CharacterSlots.CurrentCharacter(), Mathf.Clamp(value, 0, NewItemPlacement.MaxSlotSetting));
                    }
                }
            }

            UpdateSlotField();
        }

        private static void RefreshPackDropdown()
        {
            if (_packDropdown == null) return;

            var items = new List<string> { "None (game default)" };
            foreach (var pack in PackManager.Packs) items.Add(pack.Meta.Name + "  -  " + pack.Meta.Author);

            var selected = PackManager.Current == null ? 0 : PackManager.Packs.IndexOf(PackManager.Current) + 1;
            _packDropdown.SetItems(items.ToArray(), Math.Max(0, selected));
        }

        private static void SetPackStatus(string text)
        {
            if (_packStatus == null) return;
            _packStatus.text = text;
            _packStatus.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        // ---- "?" help + tooltip -------------------------------------------------------------------

        /// <summary>A small "?" that shows <paramref name="text"/> in a tooltip while the pointer is over it.</summary>
        private static void AddHelp(Transform parent, Func<string> text)
        {
            var go = NewUI("Help", parent);
            var circle = AddRounded(go, HelpColor, 11f);   // radius = half the size -> a circle
            circle.raycastTarget = true;

            var element = go.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = 22f;
            element.minHeight = element.preferredHeight = 22f;

            var mark = NewText(go.transform, "?", 15f, Color.white, TextAlignmentOptions.Center);
            mark.enableWordWrapping = false;
            var rt = mark.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var icon = go.GetComponent<RectTransform>();
            var trigger = go.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => ShowTooltip(icon, text()));
            AddTrigger(trigger, EventTriggerType.PointerExit, HideTooltip);
        }

        private static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry();
            entry.eventID = type;
            entry.callback = new EventTrigger.TriggerEvent();
            entry.callback.AddListener((UnityAction<BaseEventData>)(_ => action()));
            trigger.triggers.Add(entry);
        }

        private static void BuildTooltip(Transform parent)
        {
            _tooltip = NewUI("Tooltip", parent);
            var rect = _tooltip.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);

            var background = AddRounded(_tooltip, TooltipColor, 5f);
            background.raycastTarget = false;      // must never catch the pointer, or it would flicker

            var layout = _tooltip.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 10, 10);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var fitter = _tooltip.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _tooltipText = NewText(_tooltip.transform, "", SmallSize + 1f, Color.white, TextAlignmentOptions.TopLeft);
            var element = _tooltipText.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = TooltipWidth;

            _tooltip.SetActive(false);
        }

        private static void ShowTooltip(RectTransform icon, string text)
        {
            if (_tooltip == null || _root == null) return;

            _tooltipText.text = text;
            _tooltip.SetActive(true);

            var rect = _tooltip.GetComponent<RectTransform>();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

            var iconCorners = new Il2CppStructArray<Vector3>(4);
            icon.GetWorldCorners(iconCorners);                       // 0 = bottom-left, 2 = top-right
            var rootCorners = new Il2CppStructArray<Vector3>(4);
            _root.GetWorldCorners(rootCorners);

            var scale = (iconCorners[2].x - iconCorners[0].x) / Mathf.Max(1f, icon.rect.width);
            var width = rect.rect.width * scale;
            var height = rect.rect.height * scale;
            var gap = 8f * scale;

            // Right of the "?", top-aligned with it; flip left / shift up if it would leave the panel.
            var x = iconCorners[2].x + gap;
            if (x + width > rootCorners[2].x) x = iconCorners[0].x - gap - width;
            x = Mathf.Max(x, rootCorners[0].x);

            var y = iconCorners[2].y;
            if (y - height < rootCorners[0].y) y = rootCorners[0].y + height;
            y = Mathf.Min(y, rootCorners[2].y);

            rect.position = new Vector3(x, y, iconCorners[0].z);
        }

        private static void HideTooltip()
        {
            if (_tooltip != null) _tooltip.SetActive(false);
        }

        // ---- dropdown ---------------------------------------------------------------------------

        private sealed class DropdownControl
        {
            public RectTransform List;
            public TextMeshProUGUI HeaderLabel;
            public RectTransform Chevron;
            public Action<int> OnSelected;

            private string[] _items = new string[0];
            private int _selected;
            private readonly List<Graphic> _options = new List<Graphic>();

            public void SetItems(string[] items, int selected)
            {
                _items = items;
                _selected = selected;

                for (var i = List.childCount - 1; i >= 0; i--)
                {
                    var child = List.GetChild(i);
                    child.SetParent(null);
                    Object.Destroy(child.gameObject);
                }
                _options.Clear();

                for (var i = 0; i < _items.Length; i++)
                {
                    var index = i;
                    var option = AddButton(List, _items[i], OptionColor, OptionHeight, OptionSize);
                    AlignLeft(option);
                    _options.Add(option.targetGraphic);
                    option.onClick.AddListener((UnityAction)(() =>
                    {
                        _selected = index;
                        Highlight();
                        SetOpen(false);
                        OnSelected?.Invoke(index);
                    }));
                }

                Highlight();
            }

            public void SetSelected(int selected)
            {
                _selected = selected;
                Highlight();
            }

            public void Toggle() => SetOpen(!List.gameObject.activeSelf);

            public void SetOpen(bool open)
            {
                List.gameObject.SetActive(open);
                Chevron.localRotation = Quaternion.Euler(0f, 0f, open ? 180f : 0f);
            }

            private void Highlight()
            {
                HeaderLabel.text = _selected >= 0 && _selected < _items.Length ? _items[_selected] : "";
                for (var i = 0; i < _options.Count; i++)
                    _options[i].color = i == _selected ? AccentColor : OptionColor;
            }
        }

        private static DropdownControl AddDropdown(Transform parent, Action<int> onSelected)
        {
            var control = new DropdownControl { OnSelected = onSelected };

            var root = NewUI("Dropdown", parent);
            var layout = root.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // Takes the rest of the row.
            var rowElement = root.AddComponent<LayoutElement>();
            rowElement.flexibleWidth = 1f;
            rowElement.minWidth = 120f;

            // Header: current choice + chevron.
            var header = AddButton(root.transform, "", ButtonColor, ControlHeight, ButtonSize);
            AlignLeft(header);
            control.HeaderLabel = header.GetComponentInChildren<TextMeshProUGUI>();
            control.HeaderLabel.rectTransform.offsetMax = new Vector2(-34f, 0f);

            var chevron = NewUI("Chevron", header.transform);
            control.Chevron = chevron.GetComponent<RectTransform>();
            control.Chevron.anchorMin = control.Chevron.anchorMax = new Vector2(1f, 0.5f);
            control.Chevron.pivot = new Vector2(0.5f, 0.5f);
            control.Chevron.anchoredPosition = new Vector2(-18f, 0f);
            control.Chevron.sizeDelta = new Vector2(16f, 16f);
            AddChevronArm(chevron.transform, -2.8f, -45f);
            AddChevronArm(chevron.transform, 2.8f, 45f);

            // Option list, shown in place under the header.
            var list = NewUI("List", root.transform);
            control.List = list.GetComponent<RectTransform>();
            var listLayout = list.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 2f;
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            list.SetActive(false);

            header.onClick.AddListener((UnityAction)(() => control.Toggle()));
            return control;
        }

        private static void AddChevronArm(Transform parent, float x, float angle)
        {
            var arm = NewUI("Arm", parent);
            var image = arm.AddComponent<Image>();
            image.color = Color.white;
            image.raycastTarget = false;
            var rt = arm.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(9f, 2f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        // ---- on/off switch ----------------------------------------------------------------------

        private sealed class ToggleControl
        {
            public LeanToggle Lean;
            public Graphic Fallback;
            public TextMeshProUGUI FallbackLabel;
            public Func<bool> Get;
            public Action<bool> Set;

            public void Sync()
            {
                var on = Get();
                if (Lean != null)
                {
                    _syncing = true;
                    try { Lean.Set(on); }
                    finally { _syncing = false; }
                }
                if (Fallback != null)
                {
                    Fallback.color = on ? AccentColor : ButtonColor;
                    FallbackLabel.text = on ? "ON" : "OFF";
                }
            }
        }

        /// <summary>One row: [switch] label ... ; returns the row so more controls can be added on the right.</summary>
        private static Transform AddToggle(Transform parent, string label, Func<bool> get, Action<bool> set, Func<string> help = null, bool compact = false)
        {
            var scale = compact ? 0.55f : 0.7f; // the game's switch is big - shrink it to match the compact rows

            var control = new ToggleControl { Get = get, Set = set };
            var row = AddRow(parent);

            TextMeshProUGUI text = null;
            var template = _toggleTemplate != null ? _toggleTemplate.GetComponent<LeanToggle>() : null;

            if (template != null)
            {
                var templateRect = _toggleTemplate.GetComponent<RectTransform>();
                var width = templateRect.rect.width >= 40f && templateRect.rect.width <= 160f ? templateRect.rect.width : 100f;
                var height = templateRect.rect.height >= 24f && templateRect.rect.height <= 90f ? templateRect.rect.height : 52f;

                // A holder reserves the shrunk size; the switch inside is scaled down from its left edge.
                var holder = NewUI("ToggleHolder", row);
                var holderElement = holder.AddComponent<LayoutElement>();
                holderElement.preferredWidth = holderElement.minWidth = width * scale;
                holderElement.preferredHeight = holderElement.minHeight = height * scale;

                var clone = Object.Instantiate(_toggleTemplate, holder.transform, false);
                clone.name = "Toggle";
                clone.SetActive(true);

                var cloneRect = clone.GetComponent<RectTransform>();
                cloneRect.anchorMin = cloneRect.anchorMax = new Vector2(0f, 0.5f);
                cloneRect.pivot = new Vector2(0f, 0.5f);
                cloneRect.anchoredPosition = Vector2.zero;
                cloneRect.sizeDelta = new Vector2(width, height);
                cloneRect.localScale = new Vector3(scale, scale, 1f);

                control.Lean = clone.GetComponent<LeanToggle>();
                // The clone still points at the original setting - detach it.
                control.Lean.onOn = new UnityEvent();
                control.Lean.onOff = new UnityEvent();

                // If the template included its own label, hide it: we add our own.
                text = clone.GetComponentInChildren<TextMeshProUGUI>(true);
                if (text != null) text.gameObject.SetActive(false);
                text = null;

                control.Lean.Set(get());
                control.Lean.onOn.AddListener((UnityAction)(() => { if (!_syncing) set(true); }));
                control.Lean.onOff.AddListener((UnityAction)(() => { if (!_syncing) set(false); }));
            }
            else
            {
                // Fallback (no game switch found): a small ON/OFF button.
                var button = AddButton(row, "", ButtonColor, 30f, ButtonSize);
                GetOrAdd<LayoutElement>(button.gameObject).preferredWidth = 60f;
                control.Fallback = button.targetGraphic;
                control.FallbackLabel = button.GetComponentInChildren<TextMeshProUGUI>();
                button.onClick.AddListener((UnityAction)(() =>
                {
                    set(!get());
                    control.Sync();
                }));
            }

            var labelText = AddRowLabel(row, label, compact ? CompactRowHeight : 30f);
            if (help == null)
            {
                GetOrAdd<LayoutElement>(labelText.gameObject).flexibleWidth = 1f; // pushes anything added later to the right
            }
            else
            {
                // "name (?)" stays together; a spacer pushes whatever is added later to the right
                AddHelp(row, help);
                GetOrAdd<LayoutElement>(NewUI("Spacer", row)).flexibleWidth = 1f;
            }

            Toggles.Add(control);
            control.Sync();
            return row;
        }

        // ---- layout / widget helpers -------------------------------------------------------------

        /// <summary>Scroll view that fills the panel; returns the layout-driven content object.</summary>
        private static Transform BuildScrollArea(GameObject root)
        {
            var scrollGo = NewUI("Scroll", root.transform);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            // Inset like the General tab's boxes: clear of the Build label / close button at the top
            // and the edges at the sides (as fractions, so it holds at any UI scale).
            scrollRt.anchorMin = new Vector2(0.028f, 0.03f);
            scrollRt.anchorMax = new Vector2(0.966f, 0.905f);
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = Vector2.zero;
            var scroll = scrollGo.AddComponent<ScrollRect>();

            var viewportGo = NewUI("Viewport", scrollGo.transform);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;
            viewportGo.AddComponent<RectMask2D>();
            viewportGo.AddComponent<Image>().color = new Color(0, 0, 0, 0); // receives wheel/drag events

            var contentGo = NewUI("Content", viewportGo.transform);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0, 1);
            contentRt.anchorMax = new Vector2(1, 1);
            contentRt.pivot = new Vector2(0.5f, 1);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            var layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.padding = new RectOffset(0, 0, 0, 10);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportRt;
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;

            return contentGo.transform;
        }

        private static Transform AddColumn(Transform parent)
        {
            var go = NewUI("Column", parent);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // Equal-width columns.
            var element = go.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.preferredWidth = 0f;
            element.minWidth = 0f;
            return go.transform;
        }

        /// <summary>
        /// A compact rounded box: optional credit line, then the title with its "?" help, then the rows.
        /// </summary>
        private static Transform AddSection(Transform parent, string title, bool inspiredByIdlePlus, Func<string> help, bool compact = false)
        {
            var box = NewUI("Section", parent);
            if (inspiredByIdlePlus)
            {
                // The box itself is drawn in the border colour and the normal fill sits on top, inset by the border width.
                // The fill is ignored by the layout (and behind everything else), so nothing inside moves.
                AddRounded(box, InspiredBorderColor, 5f);
                var fill = NewUI("Fill", box.transform);
                AddRounded(fill, SectionColor, Mathf.Max(0f, 5f - InspiredBorderWidth * 0.5f));
                var fillRect = fill.GetComponent<RectTransform>();
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = new Vector2(InspiredBorderWidth, InspiredBorderWidth);
                fillRect.offsetMax = new Vector2(-InspiredBorderWidth, -InspiredBorderWidth);
                fill.AddComponent<LayoutElement>().ignoreLayout = true;
                fill.transform.SetAsFirstSibling();
            }
            else AddRounded(box, SectionColor, 5f);

            var layout = box.AddComponent<VerticalLayoutGroup>();
            layout.padding = compact ? new RectOffset(12, 12, 8, 10) : new RectOffset(16, 16, 10, 14);
            layout.spacing = compact ? 4f : 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            if (inspiredByIdlePlus)
            {
                var credit = NewText(box.transform, "Inspired by Uraxys - IdlePlus creator", 13f, MutedColor, TextAlignmentOptions.TopLeft);
                credit.fontStyle = FontStyles.Italic;
            }

            if (title != null) AddHeading(box.transform, title, help, compact);

            return box.transform;
        }

        /// <summary>A title with its "?" help, used for a feature (or a part of a combined box).</summary>
        private static void AddHeading(Transform section, string title, Func<string> help, bool compact = false)
        {
            var header = AddRow(section);
            var heading = NewText(header, title, compact ? CompactTitleSize : TitleSize, Color.white, TextAlignmentOptions.MidlineLeft);
            heading.characterSpacing = compact ? 3f : 4f; // the game's section titles are letter-spaced
            heading.enableWordWrapping = false;
            if (help != null) AddHelp(header, help);
        }

        private static void AddDivider(Transform section)
        {
            var go = NewUI("Divider", section);
            go.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.10f);
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = 1f;
            element.preferredHeight = 1f;
        }

        /// <summary>A one-line row; controls are added left to right.</summary>
        private static Transform AddRow(Transform parent)
        {
            var go = NewUI("Row", parent);
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        private static TextMeshProUGUI AddRowLabel(Transform row, string text, float height = ControlHeight)
        {
            var label = NewText(row, text, BodySize, Color.white, TextAlignmentOptions.MidlineLeft);
            label.enableWordWrapping = false;
            var element = GetOrAdd<LayoutElement>(label.gameObject);
            element.minHeight = height;
            element.preferredHeight = height;
            return label;
        }

        private static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return go;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        private static ProceduralImage AddRounded(GameObject go, Color color, float radius)
        {
            var image = go.AddComponent<ProceduralImage>();
            image.color = color;
            go.AddComponent<UniformModifier>().radius = radius;
            return image;
        }

        private static TextMeshProUGUI NewText(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            var go = NewUI("Text", parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            // Wrap inside the box instead of running past it (new TMP text defaults to no wrapping).
            // Buttons and labels turn this back off for their single-line text.
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        private static TextMeshProUGUI AddText(Transform parent, string text, float size, Color color)
            => NewText(parent, text, size, color, TextAlignmentOptions.TopLeft);

        /// <summary>A button that shares the row width equally with its siblings.</summary>
        private static void AddFlexButton(Transform row, string label, Action onClick)
        {
            var button = AddButton(row, label, ButtonColor, SmallButtonHeight, ButtonSize);
            GetOrAdd<LayoutElement>(button.gameObject).flexibleWidth = 1f;
            button.onClick.AddListener((UnityAction)(() => onClick()));
        }

        /// <summary>A small fixed-width button; returns its background so it can be greyed out.</summary>
        private static Graphic AddSmallButton(Transform row, string label, float width, Action onClick, bool compact = false, float textPadding = 12f)
        {
            var button = AddButton(row, label, ButtonColor, compact ? CompactButtonHeight : SmallButtonHeight, compact ? ButtonSize - 3f : ButtonSize - 2f, textPadding);
            var element = GetOrAdd<LayoutElement>(button.gameObject);
            element.preferredWidth = width;
            if (textPadding < 12f) element.minWidth = width;   // tight buttons (like +10) are never squeezed by a crowded row
            button.onClick.AddListener((UnityAction)(() => onClick()));
            return button.targetGraphic;
        }

        private static Button AddButton(Transform parent, string label, Color color, float height, float fontSize, float textPadding = 12f)
        {
            var go = NewUI("Button", parent);
            var image = AddRounded(go, color, 4f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None; // keep the flat colour

            var element = go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;

            var text = NewText(go.transform, label, fontSize, Color.white, TextAlignmentOptions.Center);
            text.enableWordWrapping = false;           // one line; long pack names are cut with "..."
            text.overflowMode = TextOverflowModes.Ellipsis;
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(textPadding, 0);
            rt.offsetMax = new Vector2(-textPadding, 0);
            if (textPadding < 12f) text.overflowMode = TextOverflowModes.Overflow;   // short labels: never cut to "..."
            return button;
        }

        private static void AlignLeft(Button button)
        {
            button.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.MidlineLeft;
        }
    }
}
