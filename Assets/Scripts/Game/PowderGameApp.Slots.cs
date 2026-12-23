// The SAVE and LOAD screen: ten slots, each with a picture of what is in it. The
// world stands still while it is open.
using System;
using System.IO;
using PowderGame.Simulation;
using UnityEngine;

namespace PowderGame
{
    public sealed partial class PowderGameApp
    {
        const int SlotCount = 10, SlotCols = 5;
        const float SlotW = 144f, SlotH = 126f, SlotGap = 10f, SlotTitleH = 36f, SlotTextH = 24f;

        enum Picker { None, Save, Load }

        sealed class Slot
        {
            public bool Used;
            public Texture2D Picture; // null if empty or unreadable
            public string Text;
        }

        Picker picker;
        readonly Slot[] slots = new Slot[SlotCount];
        int replacing = -1; // used slot waiting for a second click before it is overwritten

        /// <summary>Slot 0 is the file that older versions, which had a single save, used.</summary>
        static string SlotPath(int k)
        {
            return Path.Combine(Application.persistentDataPath, k == 0 ? "powder-save.bin" : "powder-save-" + (k + 1) + ".bin");
        }

        void OpenPicker(Picker kind)
        {
            bool same = picker == kind;
            ClosePicker();
            if (same) return; // clicking the same button again closes it
            CancelShape();
            picker = kind;
            for (int k = 0; k < SlotCount; k++) slots[k] = ReadSlot(SlotPath(k));
        }

        void ClosePicker()
        {
            picker = Picker.None;
            replacing = -1;
            for (int k = 0; k < SlotCount; k++)
            {
                if (slots[k] != null && slots[k].Picture != null) Destroy(slots[k].Picture);
                slots[k] = null;
            }
        }

        Slot ReadSlot(string path)
        {
            if (!File.Exists(path)) return new Slot { Text = "EMPTY" };
            var slot = new Slot { Used = true, Text = File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm") };
            try
            {
                int w, h;
                byte[] types;
                using (var f = File.OpenRead(path)) types = World.ReadPreview(f, out w, out h);
                slot.Picture = MakePicture(types, w, h);
            }
            catch (Exception ex) { Debug.LogException(ex); slot.Text = "UNREADABLE"; }
            return slot;
        }

        /// <summary>A small picture of a saved world: each pixel is the average colour of a square of dots.</summary>
        Texture2D MakePicture(byte[] types, int w, int h)
        {
            int k = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(w / (SlotW * 2), h / ((SlotH - SlotTextH) * 2))));
            int tw = Mathf.Max(1, w / k), th = Mathf.Max(1, h / k);
            var px = new Color32[tw * th];
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int sy = y * k; sy < Mathf.Min(h, y * k + k); sy++)
                    {
                        for (int sx = x * k; sx < Mathf.Min(w, x * k + k); sx++)
                        {
                            Color32 c = lut[types[sy * w + sx] * 16 + 8];
                            r += c.r;
                            g += c.g;
                            b += c.b;
                            n++;
                        }
                    }
                    px[(th - 1 - y) * tw + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            }
            Texture2D t = NewTexture(tw, th, FilterMode.Bilinear);
            t.SetPixels32(px);
            t.Apply(false);
            return t;
        }

        Rect PickerRect()
        {
            int rows = SlotCount / SlotCols;
            float w = SlotCols * (SlotW + SlotGap) + SlotGap, h = SlotTitleH + rows * (SlotH + SlotGap);
            return new Rect((canvasW - w) / 2, (canvasH - h) / 2, w, h);
        }

        Rect SlotRect(int k)
        {
            Rect p = PickerRect();
            return new Rect(p.x + SlotGap + k % SlotCols * (SlotW + SlotGap), p.y + SlotTitleH + k / SlotCols * (SlotH + SlotGap), SlotW, SlotH);
        }

        void ClickPicker(Vector2 at)
        {
            if (!PickerRect().Contains(at)) { ClosePicker(); return; }
            for (int k = 0; k < SlotCount; k++)
            {
                if (!SlotRect(k).Contains(at)) continue;
                if (picker == Picker.Save) SaveSlot(k);
                else LoadSlot(k);
                return;
            }
        }

        void SaveSlot(int k)
        {
            if (slots[k].Used && replacing != k) { replacing = k; return; }
            try
            {
                // Write it in full before touching the old save, so a failure can't lose that.
                string path = SlotPath(k), temp = path + ".tmp";
                using (var f = File.Create(temp)) world.Save(f);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                Flash("SAVED IN SLOT " + (k + 1));
                ClosePicker();
            }
            catch (Exception ex) { Debug.LogException(ex); Flash("SAVE FAILED"); }
        }

        void LoadSlot(int k)
        {
            if (!slots[k].Used) return;
            try
            {
                Snapshot saved;
                using (var f = File.OpenRead(SlotPath(k))) saved = World.ReadSave(f);
                Remember();
                world.Restore(saved);
                Flash("LOADED SLOT " + (k + 1));
                ClosePicker();
            }
            catch (Exception ex) { Debug.LogException(ex); Flash("LOAD FAILED"); }
        }

        void DrawPicker(Vector2 at)
        {
            if (picker == Picker.None) return;
            var white = new Color32(224, 224, 224, 255);
            var grey = new Color32(150, 150, 150, 255);
            Rect p = PickerRect();
            FillRect(new Rect(0, 0, canvasW, canvasH), new Color32(0, 0, 0, 150));
            FillRect(p, new Color32(64, 64, 64, 255));
            var title = new Rect(p.x + SlotGap, p.y, p.width - 2 * SlotGap, SlotTitleH);
            Shadowed(title, picker == Picker.Save ? "SAVE IN WHICH SLOT?" : "LOAD WHICH SLOT?", white, label);
            status.alignment = TextAnchor.MiddleRight;
            Shadowed(title, "Esc: cancel", grey, status);
            for (int k = 0; k < SlotCount; k++)
            {
                Slot slot = slots[k];
                Rect r = SlotRect(k);
                var box = new Rect(r.x, r.y, r.width, r.height - SlotTextH);
                bool usable = picker == Picker.Save || slot.Used, over = usable && r.Contains(at);
                FillRect(r, over ? new Color32(104, 104, 104, 255) : new Color32(44, 44, 44, 255));
                FillRect(new Rect(box.x + 2, box.y + 2, box.width - 4, box.height - 2), new Color32(0, 0, 0, 255));
                if (slot.Picture != null)
                {
                    float s = Mathf.Min((box.width - 4) / slot.Picture.width, (box.height - 2) / slot.Picture.height);
                    float w = slot.Picture.width * s, h = slot.Picture.height * s;
                    GUI.DrawTexture(new Rect(box.x + (box.width - w) / 2, box.yMax - h, w, h), slot.Picture);
                }
                var text = new Rect(r.x + 6, r.yMax - SlotTextH, r.width - 12, SlotTextH);
                status.alignment = TextAnchor.MiddleLeft;
                Shadowed(text, (k + 1).ToString(), usable ? white : grey, status);
                status.alignment = TextAnchor.MiddleRight;
                if (replacing == k) Shadowed(text, "REPLACE THIS?", new Color32(255, 144, 144, 255), status);
                else Shadowed(text, slot.Text, slot.Used ? white : grey, status);
            }
            status.alignment = TextAnchor.MiddleLeft;
        }
    }
}
