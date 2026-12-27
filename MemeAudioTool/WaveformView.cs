using UnityEditor;
using UnityEngine;

namespace MemeAudio
{
    // The waveform. Drag a yellow edge to trim, or anywhere else to move the playhead.
    class WaveformView
    {
        enum Part { Playhead, Start, End }

        const float MinLength = 0.05f;
        const float GrabDistance = 7; // pixels around a yellow edge that count as the edge

        static readonly Color Background = new Color(0.12f, 0.12f, 0.12f);
        static readonly Color Normal = new Color(0.35f, 0.8f, 1f);
        static readonly Color TooLoud = new Color(1f, 0.4f, 0.3f);
        static readonly Color CutOff = new Color(0.32f, 0.32f, 0.32f);
        static readonly Color Edge = new Color(1f, 0.8f, 0.2f);

        Part dragging;

        // True while the user is dragging the playhead
        public bool IsScrubbing { get; private set; }

        // Times are in seconds
        public void Draw(Rect r, float[] peaks, float length, float gain, ref float playhead, ref float start, ref float end)
        {
            if (peaks == null || length <= 0) return;
            HandleMouse(r, length, ref playhead, ref start, ref end);
            if (Event.current.type != EventType.Repaint) return;

            EditorGUI.DrawRect(r, Background);
            for (int x = 0; x < (int)r.width; x++)
            {
                float t = x / r.width;
                float seconds = t * length;
                float v = peaks[Mathf.Min(peaks.Length - 1, (int)(t * peaks.Length))] * gain;
                Color color = seconds < start || seconds > end ? CutOff : v > 1f ? TooLoud : Normal;
                float h = Mathf.Max(1, Mathf.Min(1, v) * r.height);
                EditorGUI.DrawRect(new Rect(r.x + x, r.y + (r.height - h) / 2, 1, h), color);
            }
            Line(r, start / length, 3, Edge);
            Line(r, end / length, 3, Edge);
            Line(r, playhead / length, 2, Color.white);
        }

        void HandleMouse(Rect r, float length, ref float playhead, ref float start, ref float end)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            float startX = r.x + start / length * r.width, endX = r.x + end / length * r.width;
            EditorGUIUtility.AddCursorRect(EdgeArea(r, startX), MouseCursor.ResizeHorizontal);
            EditorGUIUtility.AddCursorRect(EdgeArea(r, endX), MouseCursor.ResizeHorizontal);

            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (!GUI.enabled || e.button != 0 || !r.Contains(e.mousePosition)) break;
                    GUIUtility.hotControl = id;
                    GUIUtility.keyboardControl = 0; // so the number fields show the new values
                    dragging = Pick(Mathf.Abs(e.mousePosition.x - startX), Mathf.Abs(e.mousePosition.x - endX));
                    Move(r, e, length, ref playhead, ref start, ref end);
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) Move(r, e, length, ref playhead, ref start, ref end);
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
            IsScrubbing = dragging == Part.Playhead && GUIUtility.hotControl == id;
        }

        static Part Pick(float toStart, float toEnd)
        {
            if (Mathf.Min(toStart, toEnd) > GrabDistance) return Part.Playhead;
            return toStart < toEnd ? Part.Start : Part.End;
        }

        void Move(Rect r, Event e, float length, ref float playhead, ref float start, ref float end)
        {
            float seconds = Mathf.Clamp((e.mousePosition.x - r.x) / Mathf.Max(1, r.width) * length, 0, length);
            if (dragging == Part.Start) start = Mathf.Clamp(seconds, 0, Mathf.Max(0, end - MinLength));
            else if (dragging == Part.End) end = Mathf.Clamp(seconds, Mathf.Min(length, start + MinLength), length);
            else playhead = Mathf.Clamp(seconds, start, end);
            GUI.changed = true;
            e.Use();
        }

        static Rect EdgeArea(Rect r, float x)
        {
            return new Rect(x - GrabDistance, r.y, GrabDistance * 2, r.height);
        }

        static void Line(Rect r, float t, float width, Color color)
        {
            float x = Mathf.Clamp(r.x + t * r.width - width / 2, r.x, r.xMax - width);
            EditorGUI.DrawRect(new Rect(x, r.y, width, r.height), color);
        }
    }
}
