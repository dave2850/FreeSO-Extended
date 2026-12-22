using FSO.Client.UI.Model;
using FSO.Client.UI.Panels.LotControls;
using FSO.Common.Rendering.Framework.Model;
using FSO.HIT;
using FSO.SimAntics.NetPlay.Model.Commands;
using Microsoft.Xna.Framework;
using System;

namespace FSO.Client.UI.Panels.Zones
{
    /// <summary>
    /// Drag over the lot to add tiles to a zone, or to remove them. Holding ctrl does the opposite.
    /// </summary>
    public class UIZonePainter : UICustomLotControl
    {
        private UILotControl LotControl;
        private UIZoneOverlay Overlay;
        private uint ZoneUID;
        private bool Erase;

        private bool Drawing;
        private Point Start;

        public UIZonePainter(UILotControl lotControl, UIZoneOverlay overlay, uint zoneUID, bool erase)
        {
            LotControl = lotControl;
            Overlay = overlay;
            ZoneUID = zoneUID;
            Erase = erase;
        }

        public void MouseDown(UpdateState state)
        {
            HITVM.Get().PlaySoundEvent(UISounds.BuildDragToolDown);
            Start = GetTile(state);
            Drawing = true;
        }

        public void MouseUp(UpdateState state)
        {
            if (!Drawing) return;
            HITVM.Get().PlaySoundEvent(UISounds.BuildDragToolUp);
            UpdatePreview(state);
            Drawing = false;

            var area = Overlay.Preview;
            if (area.Width <= 0 || area.Height <= 0) return;
            LotControl.vm.SendCommand(new VMNetZoneEditCmd()
            {
                Mode = Overlay.PreviewErase ? VMZoneEditMode.Erase : VMZoneEditMode.Paint,
                ZoneUID = ZoneUID,
                X = (short)area.X,
                Y = (short)area.Y,
                Width = (short)area.Width,
                Height = (short)area.Height
            });
        }

        public void Update(UpdateState state, bool scrolled)
        {
            if (!Drawing && !LotControl.MouseIsOn)
            {
                Overlay.Preview = Rectangle.Empty;
                return;
            }
            UpdatePreview(state);
        }

        private void UpdatePreview(UpdateState state)
        {
            var end = GetTile(state);
            var start = Drawing ? Start : end;
            var area = new Rectangle(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
                Math.Abs(start.X - end.X) + 1, Math.Abs(start.Y - end.Y) + 1);
            Overlay.Preview = Rectangle.Intersect(area, LotControl.vm.Context.Architecture.BuildableArea);
            Overlay.PreviewErase = Erase != state.CtrlDown;
        }

        private Point GetTile(UpdateState state)
        {
            var tile = LotControl.World.EstTileAtPosWithScroll(LotControl.GetScaledPoint(state.MouseState.Position).ToVector2());
            return new Point((int)Math.Floor(tile.X), (int)Math.Floor(tile.Y));
        }

        public void Release()
        {
            Drawing = false;
            Overlay.Preview = Rectangle.Empty;
        }
    }
}
