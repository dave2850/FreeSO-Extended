using FSO.Client.UI.Framework;
using FSO.Client.UI.Panels.LotControls;
using FSO.Common;
using FSO.SimAntics.Model.TSOPlatform;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using XnaMatrix = Microsoft.Xna.Framework.Matrix; //UIElement has its own Matrix

namespace FSO.Client.UI.Panels.Zones
{
    /// <summary>
    /// Colours in the tiles of each zone on top of the lot, on the floor that is being viewed.
    /// </summary>
    public class UIZoneOverlay : UIElement, IDisposable
    {
        private static readonly Color[] ZoneColors = new Color[]
        {
            new Color(255, 214, 64),
            new Color(96, 224, 255),
            new Color(255, 140, 200),
            new Color(140, 240, 110),
            new Color(255, 160, 72),
            new Color(190, 160, 255),
            new Color(255, 255, 255),
            new Color(72, 230, 190)
        };

        private const float TILE_INSET = 0.04f;
        private const float WORLD_UNITS_PER_TILE = 3f;
        private const float FLOOR_HEIGHT = 2.95f * WORLD_UNITS_PER_TILE;
        private const float GROUND_CLEARANCE = 0.05f;

        private UILotControl LotControl;
        private BasicEffect Effect;
        private TextStyle NameStyle;
        private List<VertexPositionColor> Vertices = new List<VertexPositionColor>();

        /// <summary>The zone to draw more strongly.</summary>
        public uint SelectedUID;
        /// <summary>The area that is about to be painted or erased. Empty if there is none.</summary>
        public Rectangle Preview;
        public bool PreviewErase;

        public UIZoneOverlay(UILotControl lotControl)
        {
            LotControl = lotControl;
            NameStyle = TextStyle.Create(Color.White, 10, true);
        }

        public static Color GetColor(VMTSOZone zone)
        {
            return ZoneColors[(zone.ID - 1) % ZoneColors.Length];
        }

        public override Rectangle GetBounds()
        {
            return Rectangle.Empty;
        }

        public override void Draw(UISpriteBatch batch)
        {
            var zones = LotControl.vm.TSOState?.Zones;
            var blueprint = LotControl.vm.Context.Blueprint;
            if (!Visible || zones == null || blueprint?.Altitude == null) return;

            var gd = batch.GraphicsDevice;
            var view = GetTileProjection(gd);
            Vertices.Clear();

            var center = new Dictionary<byte, Vector3>(); //x, y, count
            for (int y = 0; y < blueprint.Height; y++)
            {
                for (int x = 0; x < blueprint.Width; x++)
                {
                    var id = zones.GetTileID(x, y);
                    if (id == 0) continue;
                    var zone = zones.GetAt(x, y);
                    if (zone == null) continue;
                    AddTile(x, y, view, GetColor(zone) * (zone.UID == SelectedUID ? 0.6f : 0.3f));

                    Vector3 total;
                    center.TryGetValue(id, out total);
                    center[id] = total + new Vector3(x + 0.5f, y + 0.5f, 1);
                }
            }

            for (int y = Preview.Top; y < Preview.Bottom; y++)
            {
                for (int x = Preview.Left; x < Preview.Right; x++)
                {
                    AddTile(x, y, view, (PreviewErase ? Color.Red : Color.White) * 0.5f);
                }
            }

            if (Vertices.Count > 0)
            {
                batch.Pause();
                DrawVertices(gd);
                batch.Resume();
            }

            foreach (var zone in zones.Zones)
            {
                Vector3 total;
                if (!center.TryGetValue(zone.ID, out total)) continue;
                var pos = Project(total.X / total.Z, total.Y / total.Z, view);
                if (pos == null) continue;
                var local = pos.Value / FSOEnvironment.DPIScaleFactor;
                DrawLocalString(batch, zone.Name, new Vector2(local.X - 100, local.Y - 10), NameStyle,
                    new Rectangle(0, 0, 200, 20), TextAlignment.Center | TextAlignment.Middle);
            }
        }

        private void DrawVertices(GraphicsDevice gd)
        {
            if (Effect == null) Effect = new BasicEffect(gd) { VertexColorEnabled = true, TextureEnabled = false, LightingEnabled = false };
            Effect.Projection = XnaMatrix.CreateOrthographicOffCenter(0, gd.Viewport.Width, gd.Viewport.Height, 0, 0, 1);
            Effect.View = XnaMatrix.Identity;
            Effect.World = XnaMatrix.Identity;

            var blend = gd.BlendState;
            var depth = gd.DepthStencilState;
            var raster = gd.RasterizerState;

            gd.BlendState = BlendState.AlphaBlend; //colours are premultiplied
            gd.DepthStencilState = DepthStencilState.None;
            gd.RasterizerState = RasterizerState.CullNone;

            var verts = Vertices.ToArray();
            foreach (var pass in Effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleList, verts, 0, verts.Length / 3);
            }

            gd.BlendState = blend;
            gd.DepthStencilState = depth;
            gd.RasterizerState = raster;
        }

        private void AddTile(int x, int y, XnaMatrix view, Color color)
        {
            var tl = Project(x + TILE_INSET, y + TILE_INSET, view);
            var tr = Project(x + 1 - TILE_INSET, y + TILE_INSET, view);
            var br = Project(x + 1 - TILE_INSET, y + 1 - TILE_INSET, view);
            var bl = Project(x + TILE_INSET, y + 1 - TILE_INSET, view);
            if (tl == null || tr == null || br == null || bl == null) return;

            var a = new VertexPositionColor(new Vector3(tl.Value, 0), color);
            var b = new VertexPositionColor(new Vector3(tr.Value, 0), color);
            var c = new VertexPositionColor(new Vector3(br.Value, 0), color);
            var d = new VertexPositionColor(new Vector3(bl.Value, 0), color);
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Vertices.Add(a);
            Vertices.Add(c);
            Vertices.Add(d);
        }

        /// <summary>
        /// Gets a transform from world space to pixels on the screen. The opposite of World.EstTileAtPosWithScroll and UILotControl.GetScaledPoint.
        /// </summary>
        private XnaMatrix GetTileProjection(GraphicsDevice gd)
        {
            var state = LotControl.World.State;
            var scale = LotControl.World.BackbufferScale;
            return state.View * state.Projection
                * XnaMatrix.CreateScale(scale, scale, 1)
                * XnaMatrix.CreateScale(gd.Viewport.Width / 2f, -gd.Viewport.Height / 2f, 1);
        }

        private Vector2? Project(float x, float y, XnaMatrix view)
        {
            var blueprint = LotControl.vm.Context.Blueprint;
            var altitude = GetAltitude(x, y) * blueprint.TerrainFactor * WORLD_UNITS_PER_TILE;
            var level = LotControl.World.State.Level;
            var pos = Vector4.Transform(new Vector4(
                x * WORLD_UNITS_PER_TILE,
                altitude + (level - 1) * FLOOR_HEIGHT + GROUND_CLEARANCE,
                y * WORLD_UNITS_PER_TILE,
                1), view);
            if (pos.W < 0.01f) return null; //behind the camera
            var viewport = GameFacade.GraphicsDevice.Viewport;
            return new Vector2(pos.X / pos.W + viewport.Width / 2f, pos.Y / pos.W + viewport.Height / 2f);
        }

        private float GetAltitude(float x, float y)
        {
            var blueprint = LotControl.vm.Context.Blueprint;
            var tx = (int)x;
            var ty = (int)y;
            var fx = x - tx;
            var fy = y - ty;
            var top = MathHelper.Lerp(blueprint.GetAltPoint(tx, ty), blueprint.GetAltPoint(tx + 1, ty), fx);
            var bottom = MathHelper.Lerp(blueprint.GetAltPoint(tx, ty + 1), blueprint.GetAltPoint(tx + 1, ty + 1), fx);
            return MathHelper.Lerp(top, bottom, fy);
        }

        public void Dispose()
        {
            Effect?.Dispose();
            Effect = null;
        }
    }
}
