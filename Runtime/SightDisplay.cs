using System;
using System.IO;
using GHPC;
using GHPC.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace T72B1985Mod
{
    // One set of drawings serves both modes. The graticule moves separately
    // from the drum index, fixed housing and eyepiece.
    internal sealed class SightDisplay
    {
        internal const float PivotY = -204.1704f;
        static Vector4[][] drawings;
        Canvas canvas;
        static Vector4[][] graticules;
        readonly static Color32 Illuminated = new Color32(255, 74, 43, 250);
        readonly static Color32 Unlit = new Color32(23, 24, 22, 220);
        SightLayer fixedMarks, graticule, drum, aperture;
        RangeMark marker;
        int width, height;
        bool prior22, tracking;
        float scale, range, velocity;
        // Angles of the 100 m divisions in the two 1A40 instrument drawings.
        static readonly float[] Ticks22 =
        {
            3.128f,
            9.644f,
            15.969f,
            22.323f,
            28.675f,
            35.155f,
            41.719f,
            48.359f,
            54.918f,
            61.685f,
            68.393f,
            75.223f,
            82.099f,
            89.058f,
            96.103f,
            103.143f,
            110.331f,
            117.538f,
            124.878f,
            132.215f,
            139.659f,
            147.131f,
            154.676f,
            162.259f,
            170.000f,
            177.804f,
            185.618f,
            193.565f,
            201.570f,
            209.616f,
            217.714f
        };
        static readonly float[] Ticks42 =
        {
            3.528f,
            10.044f,
            16.850f,
            23.700f,
            30.388f,
            37.163f,
            44.219f,
            51.211f,
            58.094f,
            65.085f,
            72.293f,
            79.419f,
            86.689f,
            93.946f,
            101.122f,
            108.489f,
            115.831f,
            123.299f,
            130.745f,
            138.355f,
            146.054f,
            153.531f,
            161.266f,
            169.049f,
            176.799f,
            184.704f,
            192.618f,
            200.565f,
            208.518f,
            216.666f,
            224.714f
        };
        internal const float DrumMaxRange = 3000f;
        internal static float DrumAngle(float range, bool uses22Artwork)
        {
            var ticks = uses22Artwork ? Ticks22 : Ticks42;
            float division = Mathf.Clamp(range, 0f, DrumMaxRange) / 100f;
            int index = Mathf.Min(Mathf.FloorToInt(division), ticks.Length - 2);
            return Mathf.Lerp(ticks[index], ticks[index + 1], division - index);
        }

        static void ReadDrawings()
        {
            if (drawings != null)
                return;
            var data = new Vector4[4][];
            using (var stream = typeof(SightDisplay).Assembly.GetManifestResourceStream("T72B1985.optic_1a40.bytes"))
            using (var r = new BinaryReader(stream))
            {
                if (new string (r.ReadChars(4)) != "1A40")
                    throw new InvalidDataException("1A40 header");
                for (int k = 0; k < data.Length; k++)
                {
                    int count = r.ReadInt32();
                    if (count < 1 || count > 8000)
                        throw new InvalidDataException("1A40 layer size");
                    var layer = data[k] = new Vector4[count];
                    for (int i = 0; i < count; i++)
                        layer[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                }

                if (stream.Position != stream.Length)
                    throw new InvalidDataException("1A40 data length");
            }

            graticules = new Vector4[data.Length][];
            for (int i = 0; i < data.Length; i += 2)
            {
                // The two 1A40 plates leave a clear band between the top
                // index and the aiming marks below it.
                graticules[i] = Array.FindAll(data[i], line => line.y >= -15f);
                data[i] = Array.FindAll(data[i], line => line.y < -15f);
            }
            drawings = data;
        }

        SightLayer Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer))
            {
                layer = 5
            };
            go.transform.SetParent(canvas.transform, false);
            var layer = go.AddComponent<SightLayer>();
            layer.raycastTarget = false;
            return layer;
        }

        void Build()
        {
            ReadDrawings();
            var top = new GameObject("T72B1985_1A40", typeof(RectTransform), typeof(Canvas))
            {
                layer = 5
            };
            canvas = top.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            fixedMarks = Layer("1A40 fixed");
            graticule = Layer("1A40 graticule");
            drum = Layer("1A40 drum");
            var laser = new GameObject("1A40 rangefinder", typeof(RectTransform), typeof(CanvasRenderer)) { layer = 5 };
            laser.transform.SetParent(top.transform, false);
            marker = laser.AddComponent<RangeMark>();
            marker.raycastTarget = false;
            laser.SetActive(false);
            aperture = Layer("1A40 eyepiece");
            width = -1;
        }

        internal void Show(Camera camera, float value, bool use22, bool lit, AmmoType displacedAmmo,
                           Transform emitter, bool ready)
        {
            float fov = camera.fieldOfView;
            if (Screen.width <= 0 || Screen.height <= 0 || fov <= 0f)
            {
                Hide();
                return;
            }

            if (!canvas)
                Build();
            if (!canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(true);
            float s = Screen.height / (2000f * Mathf.Tan(.5f * fov * Mathf.Deg2Rad));
            if (width != Screen.width || height != Screen.height || prior22 != use22 || !Mathf.Approximately(s, scale))
            {
                width = Screen.width;
                height = Screen.height;
                scale = s;
                prior22 = use22;
                int index = use22 ? 0 : 2;
                fixedMarks.Setup(drawings[index], s, new Vector2(width, height), false);
                graticule.Setup(graticules[index], s, new Vector2(width, height), false);
                drum.Setup(drawings[index + 1], s, Vector2.one * (410f * s), true);
                aperture.Setup(null, s, new Vector2(width, height), false);
            }

            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                value = 0f;
            if (!tracking)
            {
                range = value;
                velocity = 0;
                tracking = true;
            }
            else if (Time.deltaTime > 0f)
                range = Mathf.SmoothDamp(range, value, ref velocity, .13f, Mathf.Infinity, Mathf.Min(Time.deltaTime, .05f));
            var ink = lit ? Illuminated : Unlit;
            fixedMarks.SetInk(ink);
            graticule.SetInk(ink);
            drum.SetInk(ink);
            float shift = 0f;
            if (displacedAmmo != null && range > 0f && BallisticComputerRepository.Instance != null)
            {
                float angle = BallisticComputerRepository.Instance.GetSuperelevation(displacedAmmo, range);
                if (!float.IsNaN(angle) && !float.IsInfinity(angle))
                    shift = 1000f * s * Mathf.Tan(Mathf.Deg2Rad * angle);
            }
            graticule.rectTransform.anchoredPosition = Vector2.down * shift;
            // Project a direction, as GHPC does for LasePoint. Every vehicle
            // receives its own offset at spawn. Neither range nor ammunition
            // should move the mark along with the ballistic scale.
            marker.Track(emitter ? camera.transform.InverseTransformDirection(emitter.forward) : Vector3.zero, s, ready);
            if (drum.gameObject.activeSelf != (value <= DrumMaxRange))
                drum.gameObject.SetActive(value <= DrumMaxRange);
            drum.rectTransform.localRotation = Quaternion.Euler(0, 0, -DrumAngle(range, use22));
        }

        internal void Hide()
        {
            tracking = false;
            if (canvas && canvas.gameObject.activeSelf)
                canvas.gameObject.SetActive(false);
        }

        internal void Release()
        {
            Hide();
            if (canvas)
                UnityEngine.Object.Destroy(canvas.gameObject);
            canvas = null;
        }
    }

    internal sealed class SightLayer : Graphic
    {
        Vector4[] lines;
        float scale;
        bool moving;
        Color32 ink;
        internal void SetInk(Color32 color)
        {
            if (ink.r == color.r && ink.g == color.g && ink.b == color.b && ink.a == color.a)
                return;
            ink = color;
            SetVerticesDirty();
        }
        internal void Setup(Vector4[] lines, float scale, Vector2 size, bool moving)
        {
            this.lines = lines;
            this.scale = scale;
            this.moving = moving;
            rectTransform.sizeDelta = size;
            rectTransform.anchoredPosition = moving ? Vector2.down * (SightDisplay.PivotY * scale) : Vector2.zero;
            SetVerticesDirty();
        }

        static void Strip(VertexHelper v, int i)
        {
            v.AddTriangle(i, i + 1, i + 2);
            v.AddTriangle(i + 2, i + 1, i + 3);
        }

        static void Pair(VertexHelper v, Vector2 a, Vector2 b, Color32 color)
        {
            v.AddVert(a, color, Vector2.zero);
            v.AddVert(b, color, Vector2.zero);
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (lines == null)
            {
                Aperture(v);
                return;
            }

            float offset = moving ? SightDisplay.PivotY : 0f;
            float radius = Mathf.Max(.8f, scale * (moving ? .065f : .05f));
            Color32 clear = new Color32(ink.r, ink.g, ink.b, 0);
            foreach (var line in lines)
            {
                var a = new Vector2(line.x, offset - line.y) * scale;
                var b = new Vector2(line.z, offset - line.w) * scale;
                var d = (b - a).normalized;
                var n = new Vector2(-d.y, d.x);
                a -= d * radius * .5f;
                b += d * radius * .5f;
                Vector2 outside = n * (radius + .5f), inside = n * (radius - .5f);
                int first = v.currentVertCount;
                Pair(v, a - outside, b - outside, clear);
                Pair(v, a - inside, b - inside, ink);
                Pair(v, a + inside, b + inside, ink);
                Pair(v, a + outside, b + outside, clear);
                Strip(v, first);
                Strip(v, first + 2);
                Strip(v, first + 4);
            }
        }

        void Aperture(VertexHelper v)
        {
            Vector2 size = rectTransform.rect.size;
            float radius = Mathf.Min(size.y * .83f, size.x * .468f);
            float width = Mathf.Min(size.y * .1f, radius * .24f);
            const int divisions = 160, bands = 10;
            for (int j = 0; j <= bands; j++)
            {
                float r = radius + width * (j / (float)bands - .5f);
                float next = j == bands ? size.magnitude : r + width / bands;
                Color c = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, j / (float)bands));
                Color end = new Color(0, 0, 0, Mathf.SmoothStep(0, 1, (j + 1) / (float)bands));
                for (int i = 0; i <= divisions; i++)
                {
                    float theta = i * (2f * Mathf.PI / divisions);
                    var dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                    v.AddVert(dir * r, c, Vector2.zero);
                    v.AddVert(dir * next, end, Vector2.zero);
                    if (i > 0)
                        Strip(v, v.currentVertCount - 4);
                }
            }
        }
    }
}
