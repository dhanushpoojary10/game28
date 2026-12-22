using UnityEngine;
using UnityEngine.UI;

namespace Game28.Game
{
    public enum SdfShape
    {
        Rounded = 0, Plaque = 1, Disc = 2, Velvet = 3, Sun = 4, Shadow = 5, Radial = 6, TexDisc = 7, TexCard = 8, Dashed = 9,
        Room = 10, Moons = 11, HeirMark = 12, TourMat = 13, Tile = 14, Rays = 15,
    }

    /// <summary>
    /// A UI graphic drawn by the Game28/UI/Sdf shader: crisp rounded rectangles, plaques, rings, shadows, the velvet table and the
    /// sunburst at any resolution. The shape parameters are written into the vertices, so every instance shares one material and
    /// batches together. Changing a property rebuilds only this graphic's quad.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SdfGraphic : MaskableGraphic
    {
        static Material shared;

        public SdfShape shape = SdfShape.Rounded;
        public Color lineColor = Color.clear;
        public float lineWidth;
        /// <summary>Second colour. Alpha below zero means "not used". For plaques it is the bottom colour of the vertical gradient.</summary>
        public Color color2 = new Color(0, 0, 0, -1f);
        public Vector4 prm;
        public Texture tex;

        public override Texture mainTexture => tex != null ? tex : Texture2D.whiteTexture;

        public override Material defaultMaterial
        {
            get
            {
                if (shared == null)
                {
                    var sh = Resources.Load<Shader>("Game28Sdf");
                    if (sh == null) sh = Shader.Find("Game28/UI/Sdf");
                    shared = new Material(sh) { name = "Game28 SDF" };
                }
                return shared;
            }
        }

        public void Set(Color fill, Color line, float lineW)
        {
            color = fill;
            lineColor = line;
            lineWidth = lineW;
            SetVerticesDirty();
        }

        public void SetPrm(Vector4 value)
        {
            if (prm == value) return;
            prm = value;
            SetVerticesDirty();
        }

        public void SetPrm(float x, float y = 0f, float z = 0f, float w = 0f) => SetPrm(new Vector4(x, y, z, w));

        /// <summary>The sheen band of a <see cref="SdfShape.Tile"/>: centre x and half width in canvas px (from the tile centre), skew and strength.</summary>
        public void SetSheen(float centreX, float halfWidth, float skew, float strength)
        {
            var v = new Color(centreX, halfWidth, skew, strength);
            if (lineColor == v) return;
            lineColor = v;
            SetVerticesDirty();
        }

        /// <summary>Changes the border colour and width (the turn cue breathes the turn pill's border with it).</summary>
        public void SetLine(Color c, float width)
        {
            if (lineColor == c && Mathf.Approximately(lineWidth, width)) return;
            lineColor = c;
            lineWidth = width;
            SetVerticesDirty();
        }

        public void SetTexture(Texture t)
        {
            tex = t;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0f || r.height <= 0f) return;

            var info = new Vector4(r.width, r.height, (float)shape, lineWidth);
            var line = new Vector4(lineColor.r, lineColor.g, lineColor.b, lineColor.a);
            // second colour packed into one exact float (24 bits); negative means unused. Normals and tangents are avoided on purpose.
            float packed = color2.a < 0f ? -1f
                : Mathf.RoundToInt(color2.r * 255f) * 65536f + Mathf.RoundToInt(color2.g * 255f) * 256f + Mathf.RoundToInt(color2.b * 255f);
            var rgb = new Color32((byte)Mathf.RoundToInt(color.r * 255f), (byte)Mathf.RoundToInt(color.g * 255f), (byte)Mathf.RoundToInt(color.b * 255f), 255);

            for (int i = 0; i < 4; i++)
            {
                float u = (i == 2 || i == 3) ? 1f : 0f;
                float v = (i == 1 || i == 2) ? 1f : 0f;
                vh.AddVert(new UIVertex
                {
                    position = new Vector3(Mathf.Lerp(r.xMin, r.xMax, u), Mathf.Lerp(r.yMin, r.yMax, v), 0f),
                    color = rgb,
                    uv0 = new Vector4(u, v, color.a, packed),
                    uv1 = info,
                    uv2 = line,
                    uv3 = prm,
                });
            }
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            raycastTarget = false;
        }
#endif
    }

    /// <summary>Factory helpers for the SDF shapes. All sizes are in canvas pixels.</summary>
    public static class Sdf
    {
        public static SdfGraphic Make(Transform parent, string name, SdfShape shape)
        {
            var rt = UIKit.NewRect(name, parent);
            var g = rt.gameObject.AddComponent<SdfGraphic>();
            g.shape = shape;
            g.raycastTarget = false;
            return g;
        }

        public static SdfGraphic Rounded(Transform parent, string name, Color fill, float radius, Color? line = null, float lineWidth = 0f)
        {
            var g = Make(parent, name, SdfShape.Rounded);
            g.color = fill;
            g.prm = new Vector4(radius, 0, 0, 0);
            if (line.HasValue) { g.lineColor = line.Value; g.lineWidth = lineWidth; }
            return g;
        }

        /// <summary>Square or chamfered plaque with a straight-edge border. <paramref name="bottom"/> turns on a vertical gradient.</summary>
        public static SdfGraphic Plaque(Transform parent, string name, Color fill, Color line, float lineWidth, float cut, Color? bottom = null)
        {
            var g = Make(parent, name, SdfShape.Plaque);
            g.color = fill;
            g.lineColor = line;
            g.lineWidth = lineWidth;
            g.prm = new Vector4(cut, 0, 0, 0);
            if (bottom.HasValue) g.color2 = bottom.Value;
            return g;
        }

        static float Pack24(Color c) => Mathf.RoundToInt(c.r * 255f) * 65536f + Mathf.RoundToInt(c.g * 255f) * 256f + Mathf.RoundToInt(c.b * 255f);

        /// <summary>
        /// A chamfered plaque with a vertical gradient of four colour stops (top at 0, <paramref name="mid1"/> at <paramref name="p1"/>,
        /// <paramref name="mid2"/> at <paramref name="p2"/>, bottom at 1) and a sheen band. See <see cref="SdfGraphic.SetSheen"/>.
        /// </summary>
        public static SdfGraphic Tile(Transform parent, string name, Color top, Color mid1, float p1, Color mid2, float p2, Color bottom, float cut)
        {
            var g = Make(parent, name, SdfShape.Tile);
            g.color = top;
            g.color2 = bottom;
            g.lineColor = new Color(0, 1, 0, 0);
            g.prm = new Vector4(cut, Pack24(mid1), Pack24(mid2), Mathf.Floor(p1 * 1000f) * 1024f + Mathf.Floor(p2 * 1000f));
            return g;
        }

        /// <summary>Thin rays around the centre of the rect, fading out with distance (the start screen's sunburst).</summary>
        public static SdfGraphic Rays(Transform parent, string name, Color ray, float periodDeg, float widthDeg, float radiusMid, float radiusEnd)
        {
            var g = Make(parent, name, SdfShape.Rays);
            g.color = ray;
            g.prm = new Vector4(periodDeg, widthDeg, radiusMid, radiusEnd);
            return g;
        }

        public static SdfGraphic Disc(Transform parent, string name, Color fill)
        {
            var g = Make(parent, name, SdfShape.Disc);
            g.color = fill;
            return g;
        }

        /// <summary>A ring: transparent fill with a stroke drawn inside the circle.</summary>
        public static SdfGraphic Ring(Transform parent, string name, Color stroke, float width)
        {
            var g = Make(parent, name, SdfShape.Disc);
            g.color = new Color(stroke.r, stroke.g, stroke.b, 0f);
            g.lineColor = stroke;
            g.lineWidth = width;
            return g;
        }

        /// <summary>Soft shadow of a rounded rectangle of <paramref name="inner"/> size. The graphic's own rect must be larger by the blur.</summary>
        public static SdfGraphic Shadow(Transform parent, string name, Color color, float blur, Vector2 inner, float radius)
        {
            var g = Make(parent, name, SdfShape.Shadow);
            g.color = color;
            g.prm = new Vector4(blur, inner.x, inner.y, radius);
            return g;
        }

        public static SdfGraphic TexDisc(Transform parent, string name, Sprite sprite, Color background)
        {
            var g = Make(parent, name, SdfShape.TexDisc);
            g.color = Color.white;
            g.color2 = background;
            g.SetTexture(sprite != null ? sprite.texture : null);
            return g;
        }

        /// <summary>A card face: the sprite with a brightness / saturation control (1, 1 is normal).</summary>
        public static SdfGraphic Card(Transform parent, string name, Sprite sprite)
        {
            var g = Make(parent, name, SdfShape.TexCard);
            g.color = Color.white;
            g.prm = new Vector4(1, 1, 0, 0);
            g.SetTexture(sprite != null ? sprite.texture : null);
            return g;
        }
    }
}
