using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Common.Rendering.Framework.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model.TSOPlatform;
using FSO.SimAntics.NetPlay.Model.Commands;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FSO.Client.UI.Panels.Zones
{
    /// <summary>
    /// The zone tool. The owner uses this to set up zones, and roommates use it to see and rent them.
    /// </summary>
    public class UIZoneDialog : UIDialog, IDisposable
    {
        public const int DIALOG_WIDTH = 550;
        public const int DIALOG_HEIGHT = 500;

        private const int LIST_X = 20;
        private const int LIST_WIDTH = 140;
        private const int DETAIL_X = 200;
        private const int DETAIL_WIDTH = 330;
        private static readonly VMTSOZonePermissions[] Permissions = new VMTSOZonePermissions[]
        {
            VMTSOZonePermissions.Walk,
            VMTSOZonePermissions.Use,
            VMTSOZonePermissions.Place,
            VMTSOZonePermissions.Build
        };

        private UILotControl LotControl;
        private UIZoneOverlay Overlay;
        private UIZonePainter Painter;
        private Action OnClose;
        private bool Closed;

        private UIListBox ZoneList;
        private UILabel EmptyLabel;
        private UIButton NewButton;
        private UIButton DeleteButton;

        private UIContainer Details;
        private UITextEdit NameText;
        private UITextEdit RentText;
        private UIButton PeriodButton;
        private UIButton SaveButton;
        private UIButton PaintButton;
        private UIButton EraseButton;
        private UILabel TilesLabel;
        private UIButton[] TenantChecks = new UIButton[4];
        private UIButton[] OtherChecks = new UIButton[4];
        private UIListBox RoommateList;
        private UILabel StatusLabel;
        private UIButton RentButton;

        private VM vm { get { return LotControl.vm; } }

        private uint SelectedUID;
        private byte SelectedPeriod;
        //the last saved values of the zone shown in the text boxes
        private uint LoadedUID;
        private string LoadedName = "";
        private string LoadedRent = "";
        private byte LoadedPeriod;

        //used to detect changes
        private VMTSOZones LastZones;
        private int LastRevision;
        private bool LastCanEdit;
        private HashSet<uint> LastRoommates = new HashSet<uint>();
        private HashSet<uint> KnownZones;
        private bool SelectNewZone;

        /// <param name="onClose">Called when the player closes the dialog themselves.</param>
        public UIZoneDialog(UILotControl lotControl, Action onClose) : base(UIDialogStyle.Standard | UIDialogStyle.OK, true)
        {
            LotControl = lotControl;
            OnClose = onClose;
            Caption = Str(1);
            SetSize(DIALOG_WIDTH, DIALOG_HEIGHT);

            Overlay = new UIZoneOverlay(lotControl);
            lotControl.AddAt(0, Overlay);

            InitZoneList();
            Details = new UIContainer();
            Add(Details);
            InitDetails();

            OKButton.OnButtonClick += (btn) =>
            {
                Dispose();
                UIScreen.RemoveDialog(this);
                OnClose?.Invoke();
            };

            //start with a zone that means something to the player
            var zones = vm.TSOState.Zones.Zones;
            SelectedUID = (zones.FirstOrDefault(x => x.GetTenant(vm.MyUID) != null) ?? zones.FirstOrDefault())?.UID ?? 0;
            Refresh();
        }

        private static string Str(int id, params string[] args)
        {
            return GameFacade.Strings.GetString("f129", id.ToString(), args);
        }

        //==== LAYOUT ====

        private UIListBox AddListBox(int x, int y, int width, int rows, int rowHeight, UIContainer parent, params int[] columns)
        {
            var background = new UIImage(GetTexture((ulong)0x7A400000001)).With9Slice(13, 13, 13, 13);
            background.Position = new Vector2(x, y);
            background.SetSize(width, rows * rowHeight + 10);
            parent.Add(background);

            var list = new UIListBox();
            list.Columns = new UIListBoxColumnCollection();
            foreach (var column in columns)
                list.Columns.Add(new UIListBoxColumn() { Width = column, Alignment = TextAlignment.Left | TextAlignment.Middle });
            list.Position = new Vector2(x + 6, y + 5);
            list.SetSize(width - 12, rows * rowHeight);
            list.RowHeight = rowHeight;
            list.NumVisibleRows = rows;
            list.SelectionFillColor = new Color(250, 200, 140);
            list.TextStyle = CreateListStyle(TextStyle.DefaultLabel.Color);
            list.ScrollbarImage = GetTexture(0x31000000001);
            list.ScrollbarGutter = 10;
            parent.Add(list);
            list.InitDefaultSlider();
            return list;
        }

        private static UIListBoxTextStyle CreateListStyle(Color color)
        {
            return new UIListBoxTextStyle()
            {
                Normal = TextStyle.Create(color, 10),
                Highlighted = TextStyle.Create(Color.White, 10),
                Selected = TextStyle.Create(Color.Black, 10),
                Disabled = TextStyle.Create(Color.Gray, 10)
            };
        }

        private UILabel AddLabel(string caption, int x, int y, int width, UIContainer parent, TextAlignment alignment = TextAlignment.Left)
        {
            var label = new UILabel()
            {
                Caption = caption,
                Position = new Vector2(x, y),
                Size = new Vector2(width, 20),
                Alignment = alignment | TextAlignment.Middle
            };
            parent.Add(label);
            return label;
        }

        private UIButton AddButton(int caption, int x, int y, int width, UIContainer parent, ButtonClickDelegate onClick)
        {
            var button = new UIButton() { Caption = Str(caption), X = x, Y = y, Width = width };
            button.OnButtonClick += onClick;
            parent.Add(button);
            return button;
        }

        private UITextEdit AddTextBox(int x, int y, int width, int maxChars, UIContainer parent)
        {
            var text = UITextEdit.CreateTextBox();
            text.Position = new Vector2(x, y);
            text.MaxChars = maxChars;
            text.SetSize(width, 27);
            text.OnEnterPress += (elem) => Save();
            parent.Add(text);
            return text;
        }

        private void InitZoneList()
        {
            AddLabel(Str(2), LIST_X, 38, LIST_WIDTH, this);
            ZoneList = AddListBox(LIST_X, 62, LIST_WIDTH, 13, 22, this, LIST_WIDTH - 12);
            ZoneList.OnChange += (elem) =>
            {
                var item = ZoneList.SelectedItem;
                if (item != null && (uint)item.Data != SelectedUID) Select((uint)item.Data);
            };
            NewButton = AddButton(3, LIST_X, 368, LIST_WIDTH, this, (btn) =>
            {
                SelectNewZone = true;
                vm.SendCommand(new VMNetZoneEditCmd()
                {
                    Mode = VMZoneEditMode.Create,
                    Name = GetNewName()
                });
            });
            DeleteButton = AddButton(4, LIST_X, 400, LIST_WIDTH, this, (btn) => ConfirmDelete());
            EmptyLabel = AddLabel("", DETAIL_X, 62, DETAIL_WIDTH, this);
            EmptyLabel.Size = new Vector2(DETAIL_WIDTH, 120);
            EmptyLabel.Alignment = TextAlignment.Left | TextAlignment.Top;
            EmptyLabel.Wrapped = true;
        }

        private void InitDetails()
        {
            const int right = DETAIL_X + DETAIL_WIDTH;

            //name and rent, applied together with the save button
            AddLabel(Str(10), DETAIL_X, 42, 50, Details);
            NameText = AddTextBox(DETAIL_X + 55, 39, 185, VMTSOZone.MAX_NAME_LENGTH, Details);
            AddLabel(Str(11), DETAIL_X, 74, 50, Details);
            RentText = AddTextBox(DETAIL_X + 55, 71, 85, 9, Details);
            PeriodButton = AddButton(12, DETAIL_X + 150, 73, 90, Details, (btn) =>
            {
                SelectedPeriod = (SelectedPeriod == VMTSOZone.DAILY) ? VMTSOZone.WEEKLY : VMTSOZone.DAILY;
                UpdatePeriodButton();
            });
            PeriodButton.Tooltip = Str(14);
            SaveButton = AddButton(15, right - 75, 73, 75, Details, (btn) => Save());

            //tiles
            PaintButton = AddButton(16, DETAIL_X, 110, 105, Details, (btn) => TogglePainter(false));
            PaintButton.Tooltip = Str(18);
            EraseButton = AddButton(17, DETAIL_X + 115, 110, 105, Details, (btn) => TogglePainter(true));
            EraseButton.Tooltip = Str(19);
            TilesLabel = AddLabel("", DETAIL_X + 230, 112, 100, Details);

            //permissions
            const int tenantX = DETAIL_X + 130;
            const int otherX = DETAIL_X + 235;
            AddLabel(Str(20), DETAIL_X, 146, 130, Details);
            AddLabel(Str(21), tenantX, 146, 95, Details, TextAlignment.Center);
            AddLabel(Str(22), otherX, 146, 95, Details, TextAlignment.Center);
            for (int i = 0; i < Permissions.Length; i++)
            {
                var y = 168 + i * 22;
                AddLabel(Str(23 + i), DETAIL_X + 10, y, 120, Details);
                TenantChecks[i] = AddCheck(tenantX + 40, y + 2, Permissions[i], true);
                OtherChecks[i] = AddCheck(otherX + 40, y + 2, Permissions[i], false);
                TenantChecks[i].Tooltip = Str(27 + i);
                OtherChecks[i].Tooltip = Str(27 + i);
            }

            //roommates
            AddLabel(Str(31), DETAIL_X, 262, DETAIL_WIDTH, Details);
            RoommateList = AddListBox(DETAIL_X, 284, DETAIL_WIDTH - 25, 5, 24, Details, 28, 130, 95, 30);
            RoommateList.SelectionFillColor = Color.TransparentBlack;
            RoommateList.TextStyle.Selected = RoommateList.TextStyle.Normal;

            //the player's own rent
            StatusLabel = AddLabel("", DETAIL_X, 420, DETAIL_WIDTH, Details);
            StatusLabel.Size = new Vector2(DETAIL_WIDTH, 36);
            StatusLabel.Alignment = TextAlignment.Left | TextAlignment.Top;
            StatusLabel.Wrapped = true;
            RentButton = AddButton(43, DETAIL_X, 458, 130, Details, (btn) => ToggleRenting());
        }

        private UIButton AddCheck(int x, int y, VMTSOZonePermissions permission, bool tenant)
        {
            var check = new UIButton(GetTexture(0x0000083600000001)) { X = x, Y = y };
            check.OnButtonClick += (btn) =>
            {
                var zone = GetSelected();
                if (zone == null) return;
                SendUpdate(zone, zone.Name, zone.Rent, zone.RentPeriod,
                    tenant ? zone.TenantPermissions ^ permission : zone.TenantPermissions,
                    tenant ? zone.OtherPermissions : zone.OtherPermissions ^ permission);
            };
            Details.Add(check);
            return check;
        }

        //==== ACTIONS ====

        private VMTSOZone GetSelected()
        {
            return vm.TSOState.Zones.GetByUID(SelectedUID);
        }

        private void Select(uint uid)
        {
            StopPainter();
            SelectedUID = uid;
            Refresh();
        }

        private string GetNewName()
        {
            var zones = vm.TSOState.Zones.Zones;
            var number = 1;
            while (zones.Any(x => x.Name == Str(5, number.ToString()))) number++;
            return Str(5, number.ToString());
        }

        private void ConfirmDelete()
        {
            var zone = GetSelected();
            if (zone == null) return;
            UIAlert.YesNo(Str(4), Str(6, zone.Name), false, (yes) =>
            {
                if (yes) vm.SendCommand(new VMNetZoneEditCmd() { Mode = VMZoneEditMode.Delete, ZoneUID = zone.UID });
            });
        }

        private void SendUpdate(VMTSOZone zone, string name, int rent, byte period, VMTSOZonePermissions tenant, VMTSOZonePermissions other)
        {
            vm.SendCommand(new VMNetZoneEditCmd()
            {
                Mode = VMZoneEditMode.Update,
                ZoneUID = zone.UID,
                Name = name,
                Rent = rent,
                RentPeriod = period,
                TenantPermissions = tenant,
                OtherPermissions = other
            });
        }

        private void Save()
        {
            var zone = GetSelected();
            if (zone == null || !HasUnsavedChanges() || !LastCanEdit) return;

            var name = NameText.CurrentText.Trim();
            int rent;
            var rentString = RentText.CurrentText.Replace("$", "").Replace(",", "").Trim();
            if (rentString == "") rent = 0;
            else if (!int.TryParse(rentString, out rent)) rent = -1;

            if (!VMTSOZone.ValidName(name) || !VMTSOZone.ValidRent(rent, SelectedPeriod))
            {
                UIAlert.Alert(Str(7), VMTSOZone.ValidName(name) ? Str(9, VMTSOZone.MAX_RENT.ToString("##,#0")) : Str(8), false);
                return;
            }
            //show the values as the server will return them, so that the save button knows that there's nothing left to save.
            NameText.CurrentText = name;
            RentText.CurrentText = rent.ToString();
            SendUpdate(zone, name, rent, SelectedPeriod, zone.TenantPermissions, zone.OtherPermissions);
        }

        private bool HasUnsavedChanges()
        {
            return NameText.CurrentText != LoadedName || RentText.CurrentText != LoadedRent || SelectedPeriod != LoadedPeriod;
        }

        private void TogglePainter(bool erase)
        {
            var wasActive = erase ? EraseButton.Selected : PaintButton.Selected;
            StopPainter();
            if (wasActive || GetSelected() == null) return;

            LotControl.ClosePie();
            Painter = new UIZonePainter(LotControl, Overlay, SelectedUID, erase);
            LotControl.CustomControl = Painter;
            LotControl.LiveMode = false;
            PaintButton.Selected = !erase;
            EraseButton.Selected = erase;
        }

        private void StopPainter()
        {
            if (Painter == null) return;
            Painter.Release();
            if (LotControl.CustomControl == Painter)
            {
                LotControl.CustomControl = null;
                LotControl.LiveMode = true;
            }
            Painter = null;
            PaintButton.Selected = false;
            EraseButton.Selected = false;
        }

        private void ToggleRenting()
        {
            var zone = GetSelected();
            var tenant = zone?.GetTenant(vm.MyUID);
            if (tenant == null) return;

            if (zone.Rent > 0 && !tenant.AgreedTo(zone))
            {
                UIZoneRentPrompt.AskToRent(LotControl, zone, null);
                return;
            }
            UIAlert.YesNo(Str(44), Str(zone.Rent > 0 ? 45 : 46, zone.Name), false, (yes) =>
            {
                if (yes) vm.SendCommand(new VMNetZoneRentCmd() { ZoneUID = zone.UID, Accept = false });
            });
        }

        //==== REFRESH ====

        public override void Update(UpdateState state)
        {
            Invalidate();
            if (!Closed)
            {
                var lot = vm.TSOState;
                if (lot.Zones != LastZones || lot.Zones.Revision != LastRevision || !lot.Roommates.SetEquals(LastRoommates)
                    || CanEdit() != LastCanEdit) Refresh();
                SaveButton.Disabled = !LastCanEdit || !HasUnsavedChanges();
            }
            base.Update(state);
        }

        private bool CanEdit()
        {
            return VMNetZoneEditCmd.CanEdit(vm, vm.GetAvatarByPersist(vm.MyUID));
        }

        private void Refresh()
        {
            var lot = vm.TSOState;
            var zones = lot.Zones.Zones;
            var canEdit = CanEdit();

            LastZones = lot.Zones;
            LastRevision = lot.Zones.Revision;
            LastRoommates = new HashSet<uint>(lot.Roommates);
            LastCanEdit = canEdit;

            if (SelectNewZone && KnownZones != null)
            {
                var added = zones.FirstOrDefault(x => !KnownZones.Contains(x.UID));
                if (added != null)
                {
                    StopPainter();
                    SelectedUID = added.UID;
                    SelectNewZone = false;
                }
            }
            KnownZones = new HashSet<uint>(zones.Select(x => x.UID));

            var zone = GetSelected();
            if (zone == null)
            {
                StopPainter();
                zone = zones.FirstOrDefault();
                SelectedUID = zone?.UID ?? 0;
            }
            if (!canEdit) StopPainter();
            Overlay.SelectedUID = SelectedUID;

            var scroll = ZoneList.ScrollOffset;
            ZoneList.Items = zones.Select(x => new UIListBoxItem(x.UID, x.Name) { CustomStyle = CreateListStyle(UIZoneOverlay.GetColor(x)) }).ToList();
            ZoneList.SelectedIndex = zones.IndexOf(zone);
            ZoneList.ScrollOffset = Math.Max(0, Math.Min(scroll, zones.Count - ZoneList.NumVisibleRows));

            NewButton.Visible = canEdit;
            NewButton.Disabled = zones.Count >= VMTSOZones.MAX_ZONES;
            DeleteButton.Visible = canEdit;
            DeleteButton.Disabled = zone == null;

            Details.Visible = zone != null;
            EmptyLabel.Visible = zone == null;
            EmptyLabel.Caption = Str(lot.CommunityLot ? 34 : (canEdit ? 32 : 33));
            if (zone != null) RefreshDetails(zone, canEdit);
        }

        private void RefreshDetails(VMTSOZone zone, bool canEdit)
        {
            //don't replace something that the player is still changing, unless they selected a different zone.
            var rent = zone.Rent.ToString();
            if (LoadedUID != zone.UID)
            {
                NameText.CurrentText = zone.Name;
                RentText.CurrentText = rent;
                SelectedPeriod = zone.RentPeriod;
            }
            else
            {
                if (NameText.CurrentText == LoadedName) NameText.CurrentText = zone.Name;
                if (RentText.CurrentText == LoadedRent) RentText.CurrentText = rent;
                if (SelectedPeriod == LoadedPeriod) SelectedPeriod = zone.RentPeriod;
            }
            LoadedUID = zone.UID;
            LoadedName = zone.Name;
            LoadedRent = rent;
            LoadedPeriod = zone.RentPeriod;
            UpdatePeriodButton();

            NameText.Mode = canEdit ? UITextEditMode.Editor : UITextEditMode.ReadOnly;
            RentText.Mode = canEdit ? UITextEditMode.Editor : UITextEditMode.ReadOnly;
            PeriodButton.Disabled = !canEdit;
            SaveButton.Visible = canEdit;
            PaintButton.Visible = canEdit;
            EraseButton.Visible = canEdit;
            TilesLabel.Caption = Str(35, vm.TSOState.Zones.CountTiles(zone.ID).ToString());

            for (int i = 0; i < Permissions.Length; i++)
            {
                SetCheck(TenantChecks[i], (zone.TenantPermissions & Permissions[i]) > 0, canEdit);
                SetCheck(OtherChecks[i], (zone.OtherPermissions & Permissions[i]) > 0, canEdit);
            }

            RefreshRoommates(zone, canEdit);
            RefreshStatus(zone);
        }

        private void UpdatePeriodButton()
        {
            PeriodButton.Caption = Str(SelectedPeriod == VMTSOZone.DAILY ? 13 : 12);
        }

        private static void SetCheck(UIButton check, bool selected, bool enabled)
        {
            check.Selected = selected;
            check.Disabled = !enabled;
        }

        private void RefreshRoommates(VMTSOZone zone, bool canEdit)
        {
            foreach (var item in RoommateList.Items) (item.Columns[0] as UIElement)?.Removed();

            var scroll = RoommateList.ScrollOffset;
            var lot = vm.TSOState;
            RoommateList.Items = lot.Roommates.Where(x => x != lot.OwnerID).Select(id =>
            {
                var tenant = zone.GetTenant(id);
                var check = new UIButton(GetTexture(0x0000083600000001));
                SetCheck(check, tenant != null, canEdit);
                check.OnButtonClick += (btn) => ToggleTenant(zone, id);

                var person = new UIPersonButton() { AvatarId = id, FrameSize = UIPersonButtonSize.SMALL };
                person.LogicalParent = this;
                return new UIListBoxItem(id, person, lot.Names.GetNameForID(vm, id), GetTenantStatus(zone, tenant), check);
            }).ToList();
            RoommateList.ScrollOffset = Math.Max(0, Math.Min(scroll, RoommateList.Items.Count - RoommateList.NumVisibleRows));
        }

        private static string GetTenantStatus(VMTSOZone zone, VMTSOZoneTenant tenant)
        {
            if (tenant == null || zone.Rent == 0) return "";
            if (tenant.Status == VMTSOZoneRentStatus.Overdue) return Str(38);
            return Str(tenant.Status == VMTSOZoneRentStatus.Paid ? 37 : 36);
        }

        private void ToggleTenant(VMTSOZone zone, uint avatarID)
        {
            //the server may have changed this since the list was made
            var tenant = GetSelected()?.GetTenant(avatarID);
            if (tenant == null || zone.Rent == 0 || tenant.Status != VMTSOZoneRentStatus.Paid)
            {
                SendAssign(zone, avatarID, tenant == null);
                return;
            }
            UIAlert.YesNo(Str(47), Str(48, vm.TSOState.Names.GetNameForID(vm, avatarID), zone.Name), false, (yes) =>
            {
                if (yes) SendAssign(zone, avatarID, false);
            });
        }

        private void SendAssign(VMTSOZone zone, uint avatarID, bool assign)
        {
            vm.SendCommand(new VMNetZoneEditCmd()
            {
                Mode = assign ? VMZoneEditMode.Assign : VMZoneEditMode.Unassign,
                ZoneUID = zone.UID,
                AvatarID = avatarID
            });
        }

        private void RefreshStatus(VMTSOZone zone)
        {
            var tenant = zone.GetTenant(vm.MyUID);
            RentButton.Visible = tenant != null;
            if (tenant == null)
            {
                StatusLabel.Caption = "";
                return;
            }

            var mustAgree = zone.Rent > 0 && !tenant.AgreedTo(zone);
            RentButton.Caption = Str(mustAgree ? 43 : (zone.Rent > 0 ? 44 : 42));

            if (zone.Rent == 0) StatusLabel.Caption = Str(55);
            else if (tenant.Status == VMTSOZoneRentStatus.Overdue && !mustAgree) StatusLabel.Caption = Str(57);
            else if (tenant.Status == VMTSOZoneRentStatus.Paid)
            {
                var until = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(tenant.PaidUntil).ToLocalTime();
                StatusLabel.Caption = Str(mustAgree ? 58 : 56, until.ToString("g"));
            }
            else StatusLabel.Caption = Str(59, UIZoneRentPrompt.FormatRent(zone));
        }

        /// <summary>
        /// Stops painting and removes the zones from the lot view. Must be called when the dialog is removed.
        /// </summary>
        public void Dispose()
        {
            if (Closed) return;
            Closed = true;
            StopPainter();
            foreach (var item in RoommateList.Items) (item.Columns[0] as UIElement)?.Removed();
            LotControl.Remove(Overlay);
            Overlay.Dispose();
        }
    }
}
