using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Newport
{
    /// <summary>On-screen display: street and place names, speed, coordinates, minimap and the full town map.</summary>
    public class Hud : MonoBehaviour
    {
        Font font;
        Text street, near, speed, coords, prompt, loading, slot;
        public bool PhotoMode;
        RawImage mini, big;
        RectTransform miniArrow, bigArrow, bigRect;
        GameObject help, bigPanel;
        public bool MapOpen { get { return bigPanel.activeSelf; } }

        public static Hud Create()
        {
            var go = new GameObject("HUD");
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1280, 720); sc.matchWidthOrHeight = 1f;
            var h = go.AddComponent<Hud>();
            h.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            h.loading = h.Label("Loading", go.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 120), 30, TextAnchor.MiddleCenter);
            h.loading.text = "Loading Newport, Vermont…";
            return h;
        }

        public void Status(string s) { loading.text = s; }

        public void Build()
        {
            Transform t = transform;
            loading.gameObject.SetActive(false);
            Texture2D arrowTex = Arrow();
            Sprite arrow = Sprite.Create(arrowTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));

            Image frame = Panel("Minimap", t, new Vector2(0, 0), new Vector2(20, 20), new Vector2(208, 208), new Color(0, 0, 0, 0.75f));
            mini = Raw("Map", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 200));
            miniArrow = Sprite_("Me", mini.transform, arrow, 22, new Color(1f, 0.85f, 0.1f));
            Label("N", frame.transform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(30, 20), 14, TextAnchor.MiddleCenter).text = "N";

            street = Label("Street", t, new Vector2(0, 0), new Vector2(244, 66), new Vector2(700, 40), 30, TextAnchor.LowerLeft);
            near = Label("Near", t, new Vector2(0, 0), new Vector2(246, 44), new Vector2(700, 24), 17, TextAnchor.LowerLeft);
            coords = Label("Coords", t, new Vector2(0, 0), new Vector2(246, 22), new Vector2(700, 22), 14, TextAnchor.LowerLeft);
            coords.color = new Color(1, 1, 1, 0.75f);
            speed = Label("Speed", t, new Vector2(1, 0), new Vector2(-24, 24), new Vector2(300, 60), 44, TextAnchor.LowerRight);
            prompt = Label("Prompt", t, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(800, 30), 20, TextAnchor.MiddleCenter);
            slot = Label("Photo slot", t, new Vector2(0, 1), new Vector2(20, -16), new Vector2(900, 60), 18, TextAnchor.UpperLeft);
            Text att = Label("Attribution", t, new Vector2(1, 1), new Vector2(-10, -6), new Vector2(1250, 18), 11, TextAnchor.UpperRight);
            att.text = World.M.attribution; att.color = new Color(1, 1, 1, 0.6f);

            help = Panel("Help", t, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 430), new Color(0, 0, 0, 0.8f)).gameObject;
            Text ht = Label("Text", help.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 390), 18, TextAnchor.MiddleLeft);
            ht.text = "<size=28><b>Newport, Vermont</b></size>\nA drivable, walkable copy of the real town.\n\n" +
                      "<b>Click</b> the game to look around with the mouse\n<b>W A S D</b>  walk / drive      <b>Shift</b>  run\n" +
                      "<b>Space</b>  jump / handbrake\n<b>C</b>  crouch      <b>Z</b>  walk / jog\n<b>F</b>  get in or out of a car\n<b>R</b>  put the car back on the road\n" +
                      "<b>M</b>  town map (click a spot to travel there)\n<b>G</b>  ground: aerial photo / drawn map\n<b>P</b>  photo slots: which file textures the nearest wall\n<b>[</b> <b>]</b>  slower / faster mouse look\n<b>V</b> or <b>Scroll</b>  camera near / medium / far      <b>Right mouse</b>  aim (<b>Q</b> swaps shoulder)\n      <b>H</b>  show or hide this help";

            bigPanel = Panel("Town map", t, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2000, 2000), new Color(0, 0, 0, 0.82f)).gameObject;
            float mh = 640f, mw = mh * (World.M.xmax - World.M.xmin) / (World.M.zmax - World.M.zmin);
            big = Raw("Map", bigPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(mw, mh));
            bigRect = big.rectTransform;
            Label("Title", bigPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(900, 28), 20, TextAnchor.MiddleCenter).text =
                "Newport, Vermont — click anywhere to travel there · M to close";
            var shown = new List<PlaceData>();
            foreach (PlaceData p in World.Map.labels) shown.Add(p);
            foreach (PlaceData p in World.Map.places)
            {
                if (shown.Count >= 34) break;
                bool clear = true;
                foreach (PlaceData q in shown) if ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < 330f * 330f) { clear = false; break; }
                if (clear) shown.Add(p);
            }
            foreach (PlaceData p in shown)
            {
                Text l = Label(p.name, big.transform, World.UV(p.x, p.z), Vector2.zero, new Vector2(220, 16), 11, TextAnchor.MiddleCenter);
                l.text = p.name; l.color = p.cat == "water" ? new Color(0.75f, 0.9f, 1f) : Color.white;
            }
            bigArrow = Sprite_("Me", big.transform, arrow, 20, new Color(1f, 0.85f, 0.1f));
            bigPanel.SetActive(false);
        }

        public void ToggleMap() { bigPanel.SetActive(!bigPanel.activeSelf); if (bigPanel.activeSelf) help.SetActive(false); }
        public void ToggleHelp() { help.SetActive(!help.activeSelf); }
        public void HideHelp() { help.SetActive(false); }

        /// <summary>World position under the pointer on the open town map.</summary>
        public bool MapPick(Vector2 screen, out float x, out float z)
        {
            x = z = 0; Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(bigRect, screen, null, out local)) return false;
            Rect r = bigRect.rect;
            float u = (local.x - r.xMin) / r.width, v = (local.y - r.yMin) / r.height;
            if (u < 0 || u > 1 || v < 0 || v > 1) return false;
            x = Mathf.Lerp(World.M.xmin, World.M.xmax, u); z = Mathf.Lerp(World.M.zmin, World.M.zmax, v);
            return true;
        }

        public void Refresh(Vector3 pos, float heading, Vehicle car, bool canEnter, bool swimming)
        {
            RoadData road; Vector3 pt, dir;
            string s = Streets.Nearest(pos, 28f, out road, out pt, out dir, true) ? road.name : "";
            street.text = s;
            PlaceData pl = Streets.NearestPlace(pos, 140f);
            near.text = pl != null ? "near " + pl.name : (swimming ? "Lake Memphremagog" : "");
            double lat, lon; World.LatLon(pos, out lat, out lon);
            string[] pts = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            float hd = Mathf.Repeat(heading, 360f);
            coords.text = lat.ToString("F5") + "°N  " + (-lon).ToString("F5") + "°W   ·   heading " + pts[Mathf.RoundToInt(hd / 45f) % 8] +
                          "   ·   " + Mathf.RoundToInt((pos.y + World.M.lakeLevel) * 3.281f) + " ft";
            speed.text = car != null ? Mathf.RoundToInt(car.Speed * 2.237f) + " <size=18>mph</size>" : "";
            prompt.text = car != null ? "" : canEnter ? "Press F to drive" : "";

            string file; float wl, wh;
            slot.text = PhotoMode && World.NearestWall(pos, 40f, out file, out wl, out wh)
                ? "Nearest wall: <b>" + file + ".jpg</b>  (" + wl.ToString("F1") + " m wide × " + wh.ToString("F1") + " m tall)\n<size=13>Put a photo with that name in Assets/Resources/Facades to texture this wall.</size>" : "";

            Vector2 uv = World.UV(pos.x, pos.z);
            float view = car != null ? 520f : 320f;
            float w = view / (World.M.xmax - World.M.xmin), h = view / (World.M.zmax - World.M.zmin);
            mini.uvRect = new Rect(uv.x - w * 0.5f, uv.y - h * 0.5f, w, h);
            miniArrow.localRotation = Quaternion.Euler(0, 0, -heading);
            if (bigPanel.activeSelf)
            {
                bigArrow.anchorMin = bigArrow.anchorMax = uv; bigArrow.anchoredPosition = Vector2.zero;
                bigArrow.localRotation = Quaternion.Euler(0, 0, -heading);
            }
        }

        // ---- construction helpers
        RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = parent == transform ? anchor : new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }
        Text Label(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var t = Rect(name, parent, anchor, pos, size).gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = Color.white; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.85f); sh.effectDistance = new Vector2(1.2f, -1.2f);
            return t;
        }
        Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var i = Rect(name, parent, anchor, pos, size).gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }
        RawImage Raw(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var i = Rect(name, parent, anchor, pos, size).gameObject.AddComponent<RawImage>(); i.texture = World.Ground; i.raycastTarget = false; return i;
        }
        RectTransform Sprite_(string name, Transform parent, Sprite s, float size, Color c)
        {
            var i = Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<Image>();
            i.sprite = s; i.color = c; i.raycastTarget = false; return i.rectTransform;
        }
        static Texture2D Arrow()
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var p = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float half = (31 - y) * 0.42f, notch = y < 9 ? (9 - y) * 0.9f : 0;
                    float dx = Mathf.Abs(x - 15.5f);
                    bool on = dx <= half && dx >= notch - 0.5f && y >= 2;
                    p[y * 32 + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            t.SetPixels32(p); t.Apply();
            return t;
        }
    }
}
