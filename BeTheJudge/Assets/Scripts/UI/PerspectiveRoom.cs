using UnityEngine;
using UnityEngine.UIElements;

namespace BeTheJudge.UI
{
    /// <summary>
    /// The courtroom drawn in one-point perspective with Painter2D (no art needed):
    /// back wall, two side walls and a wooden floor whose planks run toward a vanishing point.
    /// That depth is what makes the flat 2D stage read as "seen from the judge's seat".
    /// </summary>
    public class PerspectiveRoom : VisualElement
    {
        // Back-wall rectangle, as fractions of the element (the far end of the room).
        // The element is oversized (see .stage__bg in main.uss: 180% wide, 140% tall) so the camera can pan
        // without showing the room's edges; these numbers put the back wall at 18-82% / 6-58% of the visible stage.
        const float BackLeft = 0.322f, BackRight = 0.678f, BackTop = 0.257f, BackBottom = 0.629f;
        const int Planks = 14;

        static readonly Color Ceiling = new(0.18f, 0.12f, 0.08f);
        static readonly Color BackWall = new(0.36f, 0.24f, 0.15f);
        static readonly Color SideWall = new(0.27f, 0.18f, 0.11f);
        static readonly Color Floor = new(0.30f, 0.21f, 0.14f);
        static readonly Color PlankLine = new(0.20f, 0.14f, 0.09f);
        static readonly Color Trim = new(0.55f, 0.40f, 0.25f);

        public PerspectiveRoom()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.right = 0; style.top = 0; style.bottom = 0;
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        void Draw(MeshGenerationContext ctx)
        {
            float w = contentRect.width, h = contentRect.height;
            if (w <= 0 || h <= 0) return;
            var p = ctx.painter2D;

            Vector2 bl = new(w * BackLeft, h * BackBottom), br = new(w * BackRight, h * BackBottom);
            Vector2 tl = new(w * BackLeft, h * BackTop), tr = new(w * BackRight, h * BackTop);

            Quad(p, Ceiling, new(0, 0), new(w, 0), tr, tl);
            Quad(p, SideWall, new(0, 0), tl, bl, new(0, h));          // left wall
            Quad(p, SideWall, tr, new(w, 0), new(w, h), br);          // right wall
            Quad(p, BackWall, tl, tr, br, bl);
            Quad(p, Floor, bl, br, new(w, h), new(0, h));

            // Floor planks converge toward the back wall.
            p.strokeColor = PlankLine;
            p.lineWidth = 2;
            for (int i = 1; i < Planks; i++)
            {
                float t = i / (float)Planks;
                p.BeginPath();
                p.MoveTo(Vector2.Lerp(bl, br, t));
                p.LineTo(new Vector2(Mathf.Lerp(-w * 0.25f, w * 1.25f, t), h));
                p.Stroke();
            }

            // Wood trim along the room's edges.
            p.strokeColor = Trim;
            p.lineWidth = 4;
            Line(p, tl, tr); Line(p, bl, br); Line(p, tl, bl); Line(p, tr, br);
            Line(p, bl, new Vector2(0, h)); Line(p, br, new Vector2(w, h));
        }

        static void Quad(Painter2D p, Color c, Vector2 a, Vector2 b, Vector2 d, Vector2 e)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(a); p.LineTo(b); p.LineTo(d); p.LineTo(e);
            p.ClosePath();
            p.Fill();
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b)
        {
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }
    }
}
