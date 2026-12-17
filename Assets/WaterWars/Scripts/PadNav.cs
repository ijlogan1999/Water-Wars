// PadNav.cs
// ---------------------------------------------------------------------------
// Menus with a controller. Every on-screen button in the game is drawn with
// PadNav.Button instead of GUI.Button. With a mouse nothing changes. With a
// controller, one button is highlighted; the D-pad or left stick moves the
// highlight to the nearest button that way, and A presses it.
//
// (How: each frame we remember where every button was drawn. The next frame,
// a push on the D-pad picks the closest button in that direction, and A makes
// that button report "clicked" once, exactly as if it had been clicked.)
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public static class PadNav
    {
        static readonly List<Rect> drawn = new List<Rect>();     // buttons drawn in the last repaint, in order
        static readonly List<Rect> building = new List<Rect>();
        static int selected = -1, clickIndex = -1, clickFrame = -1;
        static int passFrame = -1, counter;
        static EventType passType;
        static Rect selectedRect;
        static Texture2D white;

        /// Call once a frame (Hud.Update): reads the D-pad, stick and A.
        public static void Tick()
        {
            if (!WWInput.PadActive || drawn.Count == 0 || !Cursor.visible) { if (drawn.Count == 0) selected = -1; return; }
            if (selected < 0 || selected >= drawn.Count)
            {
                // Start on the button nearest where the last one was (or the first button).
                selected = 0;
                if (selectedRect.width > 0)
                {
                    float best = float.MaxValue;
                    for (int i = 0; i < drawn.Count; i++) { float d = (drawn[i].center - selectedRect.center).sqrMagnitude; if (d < best) { best = d; selected = i; } }
                }
            }
            var move = WWInput.PadMenuMove();
            if (move != Vector2Int.zero) selected = Nearest(selected, new Vector2(move.x, move.y));
            selectedRect = drawn[selected];
            if (WWInput.PadMenuPick()) { clickIndex = selected; clickFrame = Time.frameCount; }
        }

        static int Nearest(int from, Vector2 dir)
        {
            Vector2 c = drawn[from].center;
            int best = from; float bestScore = float.MaxValue;
            for (int i = 0; i < drawn.Count; i++)
            {
                if (i == from) continue;
                Vector2 to = drawn[i].center - c;
                float along = Vector2.Dot(to, dir);
                if (along <= 1f) continue;   // not that way
                float across = Mathf.Abs(to.x * dir.y - to.y * dir.x);
                float score = along + across * 2.5f;   // prefer straight ahead over far off to the side
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        /// Use this instead of GUI.Button.
        public static bool Button(Rect r, string text, GUIStyle style)
        {
            var e = Event.current;
            if (passFrame != Time.frameCount || passType != e.type)
            {
                // A new OnGUI pass: count the buttons from the start again.
                passFrame = Time.frameCount; passType = e.type; counter = 0;
                if (e.type == EventType.Repaint) { drawn.Clear(); drawn.AddRange(building); building.Clear(); }
            }
            int index = counter++;
            if (e.type == EventType.Repaint) building.Add(r);
            bool highlighted = WWInput.PadActive && Cursor.visible && index == selected;
            bool clicked = GUI.Button(r, text, style);
            if (highlighted && e.type == EventType.Repaint) Outline(r);
            if (clickIndex == index && clickFrame >= Time.frameCount - 1 && (e.type == EventType.Layout || e.type == EventType.Repaint))
            {
                clickIndex = -1;
                return true;
            }
            return clicked;
        }

        static void Outline(Rect r)
        {
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            var old = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.1f);
            float t = Mathf.Max(3f, r.height * 0.06f);
            GUI.DrawTexture(new Rect(r.x - t, r.y - t, r.width + 2 * t, t), white);
            GUI.DrawTexture(new Rect(r.x - t, r.yMax, r.width + 2 * t, t), white);
            GUI.DrawTexture(new Rect(r.x - t, r.y, t, r.height), white);
            GUI.DrawTexture(new Rect(r.xMax, r.y, t, r.height), white);
            GUI.color = old;
        }
    }
}
