// Menu, input handling, rendering and the main loop.
// Drawn with IMGUI so it needs no extra packages and works with either input system.
using System;
using PowderGame.Simulation;
using UnityEngine;

namespace PowderGame
{
    public sealed partial class PowderGameApp : MonoBehaviour
    {
        // The layout is designed in virtual units (Dot per world dot) and scaled to fill
        // the window. The sandbox takes the window's shape, with the menu underneath.
        const float Dot = 2f;
        const float RowH = 24f, MenuPad = 8f, StatusH = 26f, MenuW = 800f;
        // Smallest sandbox (the original's) and largest (to keep the frame rate up), in dots.
        const int MinW = 400, MinH = 300, MaxW = 1024, MaxH = 640;
        // Wait for the window to stop changing size before rebuilding the world.
        const float ResizeDelay = 0.3f;
        const float StepTime = 1f / 60f;
        const int ShadowBlur = 6; // dots; softens shadow edges, and hides those of lone dots
        const int GlowBlur = 2;   // air cells

        // Presets loaded within this many seconds of each other count as one step to undo.
        const float PresetBrowseTime = 5f;

        enum View { Glow, Dot, Air }
        enum Volume { High, Low, Off }

        static readonly int[] PenSizes = { 0, 1, 2, 3, 4, 6, 8, 12, 16 };
        static readonly float[] Speeds = { 1f, 2f, 0.5f };

        // Element keys, tool names, or #actions. The first three columns keep the
        // original's elements in its order; the fourth holds the newer materials.
        static readonly string[][] Menu =
        {
            new[] { "DIRT", "FIREWORKS", "GAS", "SAND", "WIND", "SAVE" },
            new[] { "WATER", "OIL", "SOAPY", "GLASS", "AIR", "LOAD" },
            new[] { "FIRE", "C4", "THUNDER", "SALT", "DRAG", "#VIEW" },
            new[] { "SEED", "STONE", "METAL", "SNOW", "WALL", "#SIDE" },
            new[] { "GUNPOWDER", "MAGMA", "BOMB", "WOOD", "ERASE", "#PEN" },
            new[] { "FAN", "VIRUS", "LASER", "MERCURY", "PLAYER", "#SPEED" },
            new[] { "ICE", "NITRO", "ACID", "CLOUD", "FIGHTER", "#START" },
            new[] { "SUPERBALL", "ANT", "BUBBLE", "STEAM", "CLEAR", "#RESET" },
            new[] { "CLONE", "TORCH", "SMOKE", "CRYO", "VOID", "#SUN" },
            new[] { "#UNDO", "#REDO", "", "#SOUND", "#SHAPE", "#PRESET" },
        };

        static float MenuH { get { return MenuPad + Menu.Length * RowH + StatusH; } }

        static readonly uint[] Hues = { 0xff4848, 0x48ff48, 0x5090ff, 0xffff48, 0xff48ff, 0x48ffff, 0xffa030, 0xffffff };

        World world;
        readonly History history = new History();
        PowderAudio sounds;
        Volume volume;
        int W, H;                 // world size in dots
        float canvasW, canvasH;   // world size in virtual units
        float resizePending = -1; // time the window size started differing from the world's
        Texture2D screen, glowTex;
        RenderTexture scaled; // the sandbox enlarged by a whole number, see Upscale()
        Color32[] pixels, airBg, glowPixels;
        float[] glow, glowTmp; // light given off, as RGB per air cell
        readonly Color32[] lut = new Color32[256 * 16];
        readonly Color32[] fireLut = new Color32[64];
        readonly Color32[] sparkLut = new Color32[8 * 16];
        readonly Color32[] surfaceLut = new Color32[256]; // lit top edge of a liquid; alpha 0 for other materials
        readonly Color32[] skyLut = new Color32[ShadowBlur * 2 + 2];
        readonly float[] emit = new float[256]; // how brightly each material glows

        string left = "DIRT", right = "ERASE";
        int pen = 3, speed;
        bool running = true;
        View view = View.Glow;
        float acc;

        // Cursor in world dots.
        Vector2 mouse = new Vector2(-100, -100), prevMouse;
        Vector2 dir = new Vector2(0, 1);
        int mouseButton = -1; // 0 = left, 1 = right
        bool mousePressed;    // a button went down since the last ApplyInput
        int spawnTimer;       // frames until the next fighter while the button is held
        bool mouseReleased;   // a button came up since the last ApplyInput
        bool shiftHeld;

        // Shape tool. A shape is dragged out from shapeStart to shapeEnd; a curve then
        // waits ("bending") for a click that sets the point it bends through.
        int preset = -1; // last preset loaded
        float presetTime = -1000; // when, or long ago if something else was done since
        Shape shape = Shape.Free;
        Shape activeShape;
        bool shaping, bending, ignoreUntilRelease;
        int shapeButton;
        Vector2 shapeStart, shapeEnd;
        bool hover;

        // Held keys: player 1 uses the arrows, player 2 uses WASD.
        static readonly KeyCode[] PlayerKeys =
        {
            KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow,
            KeyCode.A, KeyCode.D, KeyCode.W, KeyCode.S,
        };
        readonly bool[] keyDown = new bool[8];

        string flashText = "";
        float flashUntil, fpsTimer;
        int fpsSteps, fps;

        GUIStyle label, status;
        bool toggleFullscreen; // requested from OnGUI, applied in Update

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void EnsureExists()
        {
            if (FindAnyObjectByType<PowderGameApp>() == null) new GameObject("Powder Game").AddComponent<PowderGameApp>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            if (!Application.isEditor) SetFullscreen(true);
            int w, h;
            TargetSize(out w, out h);
            SetWorld(new World(w, h));
            BuildColors();
            sounds = gameObject.AddComponent<PowderAudio>();
            SetVolume((Volume)Mathf.Clamp(PlayerPrefs.GetInt("volume", 0), 0, 2));

            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(21, 21, 21, 255);
                cam.orthographic = true;
            }
        }

        void SetWorld(World w)
        {
            world = w;
            W = w.W;
            H = w.H;
            canvasW = W * Dot;
            canvasH = H * Dot;
            if (screen != null) Destroy(screen);
            if (glowTex != null) Destroy(glowTex);
            screen = NewTexture(W, H, FilterMode.Point);
            glowTex = NewTexture(w.AW, w.AH, FilterMode.Bilinear);
            pixels = new Color32[W * H];
            airBg = new Color32[w.AN];
            glowPixels = new Color32[w.AN];
            glow = new float[w.AN * 3];
            glowTmp = new float[w.AN * 3];
        }

        static Texture2D NewTexture(int w, int h, FilterMode filter)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
        }

        /// <summary>The sandbox size, in dots, that fills the window with the menu underneath.</summary>
        static void TargetSize(out int w, out int h)
        {
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            // Scale so the original 400x300 layout just fits, then grow the sandbox into the rest.
            float s = Mathf.Min(sw / (MinW * Dot), sh / (MinH * Dot + MenuH));
            w = Mathf.Clamp(Mathf.FloorToInt(sw / s / Dot / World.AS) * World.AS, MinW, MaxW);
            h = Mathf.Clamp(Mathf.FloorToInt((sh / s - MenuH) / Dot / World.AS) * World.AS, MinH, MaxH);
        }

        void OnDestroy()
        {
            if (screen != null) Destroy(screen);
            if (glowTex != null) Destroy(glowTex);
            if (scaled != null) { scaled.Release(); Destroy(scaled); }
            ClosePicker();
        }

        // -------------------------------------------------------------- loop

        void OnApplicationFocus(bool focused)
        {
            if (!focused) Array.Clear(keyDown, 0, keyDown.Length);
        }

        static void SetFullscreen(bool on)
        {
            int sw = Display.main.systemWidth, sh = Display.main.systemHeight;
            if (on) Screen.SetResolution(sw, sh, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Mathf.Min(1280, sw * 4 / 5), Mathf.Min(720, sh * 4 / 5), FullScreenMode.Windowed);
        }

        void ToggleFullscreen()
        {
#if UNITY_EDITOR
            // Screen modes don't apply in the editor; maximize the Game view instead.
            var view = UnityEditor.EditorWindow.focusedWindow;
            if (view != null) view.maximized = !view.maximized;
#else
            SetFullscreen(Screen.fullScreenMode == FullScreenMode.Windowed);
#endif
        }

        void Update()
        {
            if (toggleFullscreen) { toggleFullscreen = false; ToggleFullscreen(); }

            int tw, th;
            TargetSize(out tw, out th);
            if (tw == W && th == H) resizePending = -1;
            else if (resizePending < 0) resizePending = Time.unscaledTime;
            else if (Time.unscaledTime - resizePending > ResizeDelay)
            {
                SetWorld(world.Resized(tw, th));
                resizePending = -1;
            }

            ApplyInput();
            for (int s = 0; s < World.MaxPlayers; s++)
            {
                Player p = world.Players[s];
                if (p == null) continue;
                p.Left = keyDown[s * 4];
                p.Right = keyDown[s * 4 + 1];
                p.Jump = keyDown[s * 4 + 2];
                p.Shoot = keyDown[s * 4 + 3];
            }
            if (running && picker == Picker.None)
            {
                acc += Time.unscaledDeltaTime * Speeds[speed];
                int n = 0;
                while (acc >= StepTime && n < 4) { world.Step(); sounds.Listen(world); acc -= StepTime; n++; fpsSteps++; }
                if (n == 4) acc = 0;
                sounds.Play(n);
            }
            else
            {
                acc = 0;
                sounds.Hush();
            }

            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f)
            {
                fps = Mathf.RoundToInt(fpsSteps / fpsTimer);
                fpsSteps = 0;
                fpsTimer = 0;
            }
            Render();
        }

        /// <summary>Applies the current tool between the last and current cursor positions.</summary>
        void ApplyInput()
        {
            Vector2 d = mouse - prevMouse;
            float len = d.magnitude;
            if (len > 0.5f) dir = d / len;
            bool pressed = mousePressed, released = mouseReleased;
            mousePressed = mouseReleased = false;
            if (HandleShape(pressed, released)) { prevMouse = mouse; return; }
            if (mouseButton >= 0)
            {
                string tool = mouseButton == 1 ? right : left;
                int r = PenSizes[pen], mx = (int)mouse.x, my = (int)mouse.y;
                if (pressed && tool != "PLAYER") Remember(); // each stroke is one step to undo
                if (tool == "PLAYER")
                {
                    // One per click, centred on the cursor.
                    if (pressed)
                    {
                        Snapshot before = world.Capture();
                        if (world.AddPlayer(mx, my + Player.Height / 2) != null) Remember(before);
                        else Flash(world.Players[World.MaxPlayers - 1] != null ? "MAX 2 PLAYERS" : "NO ROOM");
                    }
                }
                else if (tool == "FIGHTER")
                {
                    // One per click, then a steady stream while held.
                    if (pressed) spawnTimer = 0;
                    if (--spawnTimer <= 0)
                    {
                        spawnTimer = 15;
                        if (world.AddFighter(mx, my + Player.Height / 2) == null && pressed)
                            Flash(world.Fighters.Count >= World.MaxFighters ? "MAX " + World.MaxFighters + " FIGHTERS" : "NO ROOM");
                    }
                }
                else if (tool == "WIND") world.Wind(mx, my, r, d.x, d.y);
                else if (tool == "AIR") world.AirBlast(mx, my, r);
                else if (tool == "DRAG") world.Drag((int)prevMouse.x, (int)prevMouse.y, r, d.x, d.y);
                else
                {
                    bool erase = tool == "ERASE";
                    byte t = erase ? E.Empty : (byte)Elements.IdOf(tool);
                    bool lone = !erase && Elements.Sparse[t] == 1;
                    int steps = lone ? 0 : Mathf.CeilToInt(len / Mathf.Max(1, r * 0.5f));
                    for (int k = 0; k <= steps; k++)
                    {
                        float f = steps > 0 ? (float)k / steps : 1;
                        int x = Mathf.RoundToInt(prevMouse.x + d.x * f), y = Mathf.RoundToInt(prevMouse.y + d.y * f);
                        if (erase) world.Erase(x, y, r);
                        else world.Brush(x, y, r, t, dir.x, dir.y);
                    }
                }
            }
            prevMouse = mouse;
        }

        static bool IsMaterialTool(string tool) { return tool == "ERASE" || Elements.IdOf(tool) >= 0; }

        /// <summary>Drives the shape tool; returns true while the mouse is busy with a shape.</summary>
        bool HandleShape(bool pressed, bool released)
        {
            if (ignoreUntilRelease)
            {
                if (mouseButton >= 0) return true;
                ignoreUntilRelease = false;
            }
            if (bending)
            {
                if (pressed)
                {
                    CommitShape((int)mouse.x, (int)mouse.y);
                    bending = false;
                    ignoreUntilRelease = true; // don't paint with the click that placed it
                }
                return true;
            }
            if (shaping)
            {
                shapeEnd = mouse;
                if (released || mouseButton < 0)
                {
                    shaping = false;
                    if (activeShape == Shape.Curve) bending = true;
                    else CommitShape(0, 0);
                }
                return true;
            }
            if (!pressed || mouseButton < 0) return false;
            if (!IsMaterialTool(mouseButton == 1 ? right : left)) return false;
            activeShape = shape != Shape.Free ? shape : shiftHeld ? Shape.Line : Shape.Free;
            if (activeShape == Shape.Free) return false;
            shaping = true;
            shapeButton = mouseButton;
            shapeStart = shapeEnd = mouse;
            return true;
        }

        void CommitShape(int bendX, int bendY)
        {
            string tool = shapeButton == 1 ? right : left;
            if (!IsMaterialTool(tool)) return;
            bool erase = tool == "ERASE";
            Remember();
            world.DrawShape(activeShape, (int)shapeStart.x, (int)shapeStart.y, (int)shapeEnd.x, (int)shapeEnd.y,
                bendX, bendY, PenSizes[pen], erase ? E.Empty : (byte)Elements.IdOf(tool), erase);
        }

        void CancelShape()
        {
            shaping = bending = false;
            ignoreUntilRelease = mouseButton >= 0;
        }

        // ------------------------------------------------------------ render

        static Color32 ToColor(uint rgb, float k)
        {
            return new Color32(Channel(rgb, 16, k), Channel(rgb, 8, k), Channel(rgb, 0, k), 255);
        }

        static byte Channel(uint rgb, int shift, float k)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(((rgb >> shift) & 255) * k), 0, 255);
        }

        static uint Lerp(uint a, uint b, float f)
        {
            uint r = 0;
            for (int s = 0; s <= 16; s += 8)
                r |= (uint)Mathf.RoundToInt(((a >> s) & 255) * (1 - f) + ((b >> s) & 255) * f) << s;
            return r;
        }

        void BuildColors()
        {
            for (int t = 0; t < Elements.Defs.Length; t++)
                for (int s = 0; s < 16; s++) lut[t * 16 + s] = ToColor(Elements.Color[t], 0.86f + s / 15f * 0.28f);
            for (int l = 0; l < 64; l++)
            {
                float f = l / 63f;
                fireLut[l] = ToColor(f < 0.4f ? Lerp(0x601000, 0xff4010, f / 0.4f) : Lerp(0xff4010, 0xffe070, (f - 0.4f) / 0.6f), 1);
            }
            for (int h = 0; h < 8; h++)
                for (int l = 0; l < 16; l++) sparkLut[h * 16 + l] = ToColor(Hues[h], 0.3f + l / 15f * 0.7f);
            for (int t = 0; t < Elements.Defs.Length; t++)
                if (Elements.State[t] == MoveState.Liquid) surfaceLut[t] = ToColor(Lerp(Elements.Color[t], 0xffffff, 0.3f), 1);
            emit[E.Fire] = emit[E.Magma] = emit[E.Torch] = emit[E.Wood] = emit[E.Spark] = emit[E.Rocket] = 1;
            emit[E.Thunder] = emit[E.Laser] = emit[E.Bolt] = emit[E.Metal] = emit[E.Mercury] = 1.5f;
        }

        static Color32 Scale(Color32 c, float f)
        {
            return new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), 255);
        }

        void Render()
        {
            byte[] type = world.Type, shade = world.Shade;
            short[] life = world.Life;
            int frame = world.Frame, aw = world.AW;
            bool airView = view == View.Air, glowing = view == View.Glow;
            var bg = new Color32(0, 0, 0, 255);
            // Sunlit sky is faintly blue, so clouds and roofs cast visible (soft-edged) shadows.
            bool sun = world.Sun != World.SunLevel.Off;
            var sky = world.Sun == World.SunLevel.High ? new Color32(18, 22, 48, 255) : new Color32(9, 11, 26, 255);
            for (int k = 0; k < skyLut.Length; k++) skyLut[k] = Scale(sky, k / (skyLut.Length - 1f));
            int[] sunTop = world.SunTop;
            var charged = new Color32(255, 255, 192, 255);
            var laser = new Color32(255, 64, 64, 255);
            var bolt = new Color32(255, 255, 192, 255);
            if (glowing) Array.Clear(glow, 0, glow.Length);
            bool anyGlow = false;

            if (airView)
            {
                float[] ap = world.Pressure, avx = world.AirVx, avy = world.AirVy;
                for (int i = 0; i < world.AN; i++)
                {
                    float p = ap[i], v = Mathf.Sqrt(avx[i] * avx[i] + avy[i] * avy[i]);
                    airBg[i] = new Color32((byte)Mathf.Min(255, p > 0 ? p * 12 : 0), (byte)Mathf.Min(255, v * 25),
                        (byte)Mathf.Min(255, p < 0 ? -p * 12 : 0), 255);
                }
            }

            for (int y = 0; y < H; y++)
            {
                int row = y * W, arow = (y >> 2) * aw, dst = (H - 1 - y) * W; // textures are bottom-up
                int lit = 0; // sunlit columns within ShadowBlur of x
                if (sun) for (int k = -ShadowBlur - 1; k < ShadowBlur; k++) if (y < sunTop[Mathf.Clamp(k, 0, W - 1)]) lit++;
                for (int x = 0; x < W; x++)
                {
                    if (sun)
                    {
                        if (y < sunTop[Mathf.Min(x + ShadowBlur, W - 1)]) lit++;
                        if (y < sunTop[Mathf.Max(x - ShadowBlur - 1, 0)]) lit--;
                    }
                    int i = row + x;
                    byte t = type[i];
                    Color32 c;
                    switch (t)
                    {
                        case E.Empty: c = airView ? airBg[arow + (x >> 2)] : sun ? skyLut[lit] : bg; break;
                        case E.Fire: c = fireLut[Mathf.Min(63, life[i] * 2)]; break;
                        case E.Magma: c = lut[t * 16 + (((shade[i] + frame) >> 2) & 15)]; break;
                        case E.Metal: case E.Mercury: c = life[i] > 0 ? charged : lut[t * 16 + (shade[i] >> 4)]; break;
                        case E.Wood: // glowing embers while burning
                            c = life[i] > 0 ? fireLut[24 + ((shade[i] + frame) & 31)] : lut[t * 16 + (shade[i] >> 4)];
                            break;
                        case E.Smoke: c = Scale(lut[t * 16 + (shade[i] >> 4)], Mathf.Min(1, life[i] / 40f)); break; // fades out
                        case E.Steam: c = Scale(lut[t * 16 + (shade[i] >> 4)], 0.6f); break; // thin, so not as bright as snow
                        case E.Void: c = lut[t * 16 + (((shade[i] + frame) >> 1) & 15)]; break;
                        case E.Cloud: // darker the more steam it holds
                            c = Scale(lut[t * 16 + (shade[i] >> 4)], 1 - 0.6f * Mathf.Min(1, (float)life[i] / World.CloudCapacity));
                            break;
                        case E.Spark: c = sparkLut[(shade[i] & 7) * 16 + Mathf.Clamp(life[i], 0, 15)]; break;
                        case E.Bolt: c = Scale(world.Vx[i] != 0 ? laser : bolt, Mathf.Min(1, 0.2f + life[i] * 0.1f)); break;
                        default:
                            c = lut[t * 16 + (shade[i] >> 4)];
                            if (surfaceLut[t].a != 0 && y > 0 && type[i - W] == E.Empty) c = surfaceLut[t];
                            break;
                    }
                    pixels[dst + x] = c;

                    float e = emit[t];
                    if (e == 0 || !glowing || ((t == E.Metal || t == E.Mercury || t == E.Wood) && life[i] <= 0)) continue;
                    int g = (arow + (x >> 2)) * 3;
                    glow[g] += c.r * e;
                    glow[g + 1] += c.g * e;
                    glow[g + 2] += c.b * e;
                    anyGlow = true;
                }
            }
            if (glowing) RenderGlow(anyGlow);
            DrawPlayers();
            DrawShapePreview();
            DrawCursor();
            screen.SetPixels32(pixels);
            screen.Apply(false);
            Upscale();
        }

        /// <summary>
        /// Enlarges the sandbox by the next whole number above its size on screen, to be
        /// shrunk smoothly to fit. Stretching it straight to, say, 2.5 screen pixels per dot
        /// would make some dots 2 pixels wide and others 3.
        /// </summary>
        void Upscale()
        {
            float s;
            Vector2 offset;
            Fit(out s, out offset);
            int k = Mathf.Clamp(Mathf.CeilToInt(s * Dot - 0.01f), 1, 8);
            if (scaled == null || scaled.width != W * k || scaled.height != H * k)
            {
                if (scaled != null) { scaled.Release(); Destroy(scaled); }
                scaled = new RenderTexture(W * k, H * k, 0) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            Graphics.Blit(screen, scaled);
            RenderTexture.active = null;
        }

        /// <summary>Spreads out the light collected in glow and turns it into a see-through overlay.</summary>
        void RenderGlow(bool any)
        {
            int aw = world.AW, ah = world.AH;
            if (any)
            {
                for (int pass = 0; pass < 2; pass++) // two box blurs each way make a smooth falloff
                {
                    BoxBlur(glow, glowTmp, aw, ah, 3, aw * 3);
                    BoxBlur(glowTmp, glow, ah, aw, aw * 3, 3);
                }
            }
            for (int y = 0; y < ah; y++)
            {
                for (int x = 0; x < aw; x++)
                {
                    int g = (y * aw + x) * 3;
                    float r0 = glow[g], g0 = glow[g + 1], b0 = glow[g + 2], m = Mathf.Max(r0, Mathf.Max(g0, b0));
                    Color32 c = default(Color32);
                    if (m > 1) c = new Color32((byte)(r0 / m * 255), (byte)(g0 / m * 255), (byte)(b0 / m * 255), (byte)(110 * m / (m + 500)));
                    glowPixels[(ah - 1 - y) * aw + x] = c;
                }
            }
            glowTex.SetPixels32(glowPixels);
            glowTex.Apply(false);
        }

        /// <summary>Averages RGB triples along lines of n cells spaced step apart, for each of the lines spaced lineStep apart.</summary>
        static void BoxBlur(float[] src, float[] dst, int n, int lines, int step, int lineStep)
        {
            const float scale = 1f / (GlowBlur * 2 + 1);
            for (int line = 0; line < lines; line++)
            {
                for (int channel = 0; channel < 3; channel++)
                {
                    int first = line * lineStep + channel;
                    float sum = 0;
                    for (int k = 0; k < GlowBlur; k++) sum += src[first + k * step];
                    for (int k = 0; k < n; k++)
                    {
                        if (k + GlowBlur < n) sum += src[first + (k + GlowBlur) * step];
                        if (k > GlowBlur) sum -= src[first + (k - GlowBlur - 1) * step];
                        dst[first + k * step] = sum * scale;
                    }
                }
            }
        }

        // Stick figure, relative to the feet. Head is 3x3 at rows -9..-7.
        static readonly int[] TorsoY = { -6, -5, -4 };
        static readonly int[] LegsAX = { 0, -1, -1, -2, 1, 1, 2 }; // stride
        static readonly int[] LegsAY = { -3, -2, -1, 0, -2, -1, 0 };
        static readonly int[] LegsBX = { 0, 0, -1, -1, 1, 1 };      // passing
        static readonly int[] LegsBY = { -3, -2, -1, 0, -1, 0 };

        void DrawPlayers()
        {
            var playerBody = new Color32(232, 232, 232, 255);
            var fighterBody = new Color32(255, 128, 128, 255);
            var hurt = new Color32(255, 240, 96, 255);
            for (int s = 0; s < World.MaxPlayers; s++)
            {
                Player p = world.Players[s];
                if (p == null) continue;
                Color32 body = p.Hurt > 0 ? hurt : playerBody;
                DrawFigure(p, body, p.Held != 0 ? lut[p.Held * 16 + 12] : body);
            }
            foreach (Player f in world.Fighters)
            {
                Color32 body = f.Hurt > 0 ? hurt : fighterBody;
                DrawFigure(f, body, body);
            }
        }

        void DrawFigure(Player p, Color32 body, Color32 head)
        {
            int fx = Mathf.FloorToInt(p.X), fy = Mathf.FloorToInt(p.Y);
            for (int y = -9; y <= -7; y++)
                for (int x = -1; x <= 1; x++) Plot(fx + x, fy + y, head);
            foreach (int y in TorsoY) Plot(fx, fy + y, body);
            // Arms hang down, except the front one shoots straight out while punching.
            for (int side = -1; side <= 1; side += 2)
            {
                if (p.Punch > 0 && side == p.Facing)
                    for (int k = 1; k <= 3; k++) Plot(fx + side * k, fy - 5, body);
                else
                {
                    Plot(fx + side, fy - 5, body);
                    Plot(fx + side * 2, fy - 4, body);
                }
            }
            bool stride = !p.Grounded || ((p.Walk >> 3) & 1) == 0;
            int[] lx = stride ? LegsAX : LegsBX, ly = stride ? LegsAY : LegsBY;
            for (int k = 0; k < lx.Length; k++) Plot(fx + lx[k], fy + ly[k], body);
        }

        /// <summary>Outlines the shape being drawn, in the colour of its material (red for erasing).</summary>
        void DrawShapePreview()
        {
            if (!shaping && !bending) return;
            string tool = shapeButton == 1 ? right : left;
            int id = Elements.IdOf(tool);
            Color32 c = id > 0 ? lut[id * 16 + 15] : new Color32(255, 80, 80, 255);
            int bx = (int)mouse.x, by = (int)mouse.y;
            if (shaping) { bx = (int)((shapeStart.x + shapeEnd.x) / 2); by = (int)((shapeStart.y + shapeEnd.y) / 2); } // straight until bent
            World.TraceShape(activeShape, (int)shapeStart.x, (int)shapeStart.y, (int)shapeEnd.x, (int)shapeEnd.y, bx, by,
                (x, y) => Plot(x, y, c));
        }

        void Plot(int x, int y, Color32 c)
        {
            if (x >= 0 && x < W && y >= 0 && y < H) pixels[(H - 1 - y) * W + x] = c;
        }

        void DrawCursor()
        {
            if (!hover) return;
            int r = PenSizes[pen], mx = (int)mouse.x, my = (int)mouse.y;
            float ro = (r + 0.5f) * (r + 0.5f), ri = r > 0 ? (r - 0.5f) * (r - 0.5f) : -1;
            var c = new Color32(144, 144, 144, 255);
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 > ro || d2 <= ri) continue;
                    int x = mx + dx, y = my + dy;
                    if (x >= 0 && x < W && y >= 0 && y < H && world.Type[y * W + x] == 0) pixels[(H - 1 - y) * W + x] = c;
                }
            }
        }

        // --------------------------------------------------------------- GUI

        void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
                status = new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Normal };
            }

            float vw = canvasW, vh = canvasH + MenuH, s;
            Vector2 offset;
            Fit(out s, out offset);
            GUI.matrix = Matrix4x4.TRS(new Vector3(offset.x, offset.y, 0), Quaternion.identity, new Vector3(s, s, 1));

            Event e = Event.current;
            HandleCanvasEvents(e);

            if (e.type == EventType.Repaint)
            {
                var canvas = new Rect(0, 0, canvasW, canvasH);
                GUI.DrawTexture(canvas, scaled != null ? (Texture)scaled : screen);
                if (view == View.Glow) GUI.DrawTexture(canvas, glowTex);
                FillRect(new Rect(0, canvasH, vw, vh - canvasH), new Color32(64, 64, 64, 255));
            }
            DrawMenu(e);
            DrawStatus(vh);
            if (e.type == EventType.Repaint) DrawPicker(e.mousePosition);
        }

        /// <summary>Scale (screen pixels per virtual unit) and position that fit the layout in the window.</summary>
        void Fit(out float s, out Vector2 offset)
        {
            float vw = canvasW, vh = canvasH + MenuH;
            s = Mathf.Min(Screen.width / vw, Screen.height / vh);
            offset = new Vector2((Screen.width - vw * s) / 2, (Screen.height - vh * s) / 2);
        }

        /// <summary>Screen rectangle of the menu entry at Menu[row][col]; the menu is centred under the sandbox.</summary>
        Rect MenuCell(int row, int col)
        {
            float colW = MenuW / 6, x0 = (canvasW - MenuW) / 2;
            return new Rect(x0 + col * colW, canvasH + MenuPad + row * RowH, colW, RowH);
        }

        void HandleCanvasEvents(Event e)
        {
            Vector2 mp = e.mousePosition;
            shiftHeld = e.shift;
            bool inside = mp.x >= 0 && mp.x < canvasW && mp.y >= 0 && mp.y < canvasH;
            hover = inside && picker == Picker.None;
            if (hover || mouseButton >= 0) mouse = new Vector2(Mathf.Floor(mp.x / Dot), Mathf.Floor(mp.y / Dot));

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (hover && (e.button == 0 || e.button == 1))
                    {
                        mouseButton = e.button;
                        mousePressed = true;
                        prevMouse = mouse;
                        e.Use();
                    }
                    else if (inside)
                    {
                        if (e.button == 0) ClickPicker(mp);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (mouseButton >= 0) { mouseButton = -1; mouseReleased = true; e.Use(); }
                    break;
                case EventType.ScrollWheel:
                    if (hover)
                    {
                        pen = Mathf.Clamp(pen + (e.delta.y < 0 ? 1 : -1), 0, PenSizes.Length - 1);
                        e.Use();
                    }
                    break;
                case EventType.KeyDown:
                case EventType.KeyUp:
                {
                    bool down = e.type == EventType.KeyDown;
                    if (down && e.keyCode == KeyCode.Space) { running = !running; e.Use(); break; }
                    if (down && e.keyCode == KeyCode.Escape)
                    {
                        if (picker != Picker.None) ClosePicker(); else CancelShape();
                        e.Use();
                        break;
                    }
                    if (down && (e.control || e.command))
                    {
                        bool undo = e.keyCode == KeyCode.Z && !e.shift;
                        if (undo || e.keyCode == KeyCode.Y || e.keyCode == KeyCode.Z) { TimeTravel(undo); e.Use(); }
                        break; // Ctrl+S and the like shouldn't move a player
                    }
                    int k = Array.IndexOf(PlayerKeys, e.keyCode);
                    if (k >= 0) { keyDown[k] = down; e.Use(); }
                    else if (down && e.keyCode == KeyCode.F11) { toggleFullscreen = true; e.Use(); }
                    break;
                }
            }
        }

        void DrawMenu(Event e)
        {
            for (int row = 0; row < Menu.Length; row++)
            {
                for (int col = 0; col < 6; col++)
                {
                    string key = Menu[row][col];
                    if (key.Length == 0) continue;
                    Rect rect = MenuCell(row, col);
                    bool isAction = key[0] == '#' || key == "SAVE" || key == "LOAD" || key == "CLEAR";

                    if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
                    {
                        if (key != "SAVE" && key != "LOAD") ClosePicker();
                        if (isAction)
                        {
                            if (e.button == 0) DoAction(key);
                            else if (e.button == 1 && key == "#PRESET") LoadPreset(preset - 1); // right-click: previous
                        }
                        else if (e.button == 0) left = key;
                        else if (e.button == 1) right = key;
                        e.Use();
                    }
                    if (e.type != EventType.Repaint) continue;

                    if (rect.Contains(e.mousePosition)) FillRect(rect, new Color32(80, 80, 80, 255));
                    if (left == key) FillRect(new Rect(rect.x + 5, rect.y + 4, 7, 7), new Color32(255, 48, 48, 255));
                    if (right == key) FillRect(new Rect(rect.x + 5, rect.yMax - 11, 7, 7), new Color32(48, 96, 255, 255));
                    string text;
                    Color color;
                    Describe(key, out text, out color);
                    var textRect = new Rect(rect.x + 16, rect.y, rect.width - 16, rect.height);
                    Shadowed(textRect, text, color, label);
                }
            }
        }

        void Describe(string key, out string text, out Color color)
        {
            color = new Color32(255, 144, 144, 255);
            switch (key)
            {
                case "WIND": text = key; color = new Color32(102, 136, 255, 255); return;
                case "AIR": text = key; color = new Color32(192, 192, 255, 255); return;
                case "DRAG": text = key; color = new Color32(224, 224, 224, 255); return;
                case "ERASE": text = key; color = new Color32(160, 160, 160, 255); return;
                case "PLAYER": text = key; color = new Color32(240, 220, 220, 255); return;
                case "FIGHTER": text = key; color = new Color32(255, 140, 140, 255); return;
                case "#VIEW": text = "VIEW " + view.ToString().ToUpperInvariant(); return;
                case "#SIDE": text = world.SidesOpen ? "SIDE-ON" : "SIDE-OFF"; return;
                case "#PEN": text = "PEN-S " + PenSizes[pen]; return;
                case "#SPEED": text = Speeds[speed] < 1 ? "SPEED/2" : "SPEEDx" + Speeds[speed]; return;
                case "#START": text = running ? "STOP" : "START"; return;
                case "#RESET": text = "RESET"; return;
                case "#UNDO": text = "UNDO"; color = history.CanUndo ? color : new Color32(140, 110, 110, 255); return;
                case "#REDO": text = "REDO"; color = history.CanRedo ? color : new Color32(140, 110, 110, 255); return;
                case "#SOUND": text = "SOUND " + volume.ToString().ToUpperInvariant(); return;
                case "#PRESET": text = "PRESETS"; color = new Color32(255, 200, 120, 255); return;
                case "#SHAPE": // the drawing mode; click to cycle
                    text = shape == Shape.Free ? "FREEHAND" : shape.ToString().ToUpperInvariant();
                    color = new Color32(160, 255, 200, 255);
                    return;
                case "#SUN":
                    text = world.Sun == World.SunLevel.Off ? "SUN OFF" : world.Sun == World.SunLevel.Low ? "SUN LOW" : "SUN HIGH";
                    color = new Color32(255, 220, 96, 255);
                    return;
            }
            int id = Elements.IdOf(key);
            if (id < 0) { text = key; return; }
            text = Elements.Defs[id].Label;
            uint c = Elements.Color[id];
            // Brighten so dark materials stay readable on the grey panel.
            color = new Color32(Bright(c, 16), Bright(c, 8), Bright(c, 0), 255);
        }

        static byte Bright(uint rgb, int shift)
        {
            return (byte)Mathf.Min(255, Mathf.RoundToInt(((rgb >> shift) & 255) * 0.7f + 90));
        }

        void DrawStatus(float bottom)
        {
            if (Event.current.type != EventType.Repaint) return;
            var white = new Color32(224, 224, 224, 255);
            var grey = new Color32(160, 160, 160, 255);
            string msg = Time.unscaledTime < flashUntil ? flashText : running ? "POWDER REMAKE" : "PAUSED";
            string stats = fps + "fps dot" + world.Count;
            const string hint = "Ctrl+Z: undo · arrows/WASD: player · F11: full screen";
            float sy = bottom - StatusH;
            Shadowed(new Rect(8, sy, 220, StatusH), stats, white, status);
            status.alignment = TextAnchor.MiddleCenter;
            Shadowed(new Rect(0, sy, canvasW, StatusH), msg, white, status);
            status.alignment = TextAnchor.MiddleRight;
            Shadowed(new Rect(0, sy, canvasW - 8, StatusH), hint, grey, status);
            status.alignment = TextAnchor.MiddleLeft;
        }

        static void Shadowed(Rect r, string text, Color color, GUIStyle style)
        {
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        static void FillRect(Rect r, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // ----------------------------------------------------------- actions

        /// <summary>Call just before anything the user does to the world, so it can be undone.</summary>
        void Remember()
        {
            history.Push(world);
            presetTime = -1000;
        }

        void Remember(Snapshot before)
        {
            history.Push(world, before);
            presetTime = -1000;
        }

        void TimeTravel(bool undo)
        {
            if (picker != Picker.None) return;
            CancelShape();
            presetTime = -1000;
            if (undo) Flash(history.Undo(world) ? "UNDONE" : "NOTHING TO UNDO");
            else Flash(history.Redo(world) ? "REDONE" : "NOTHING TO REDO");
        }

        void SetVolume(Volume v)
        {
            volume = v;
            AudioListener.volume = v == Volume.High ? 1 : v == Volume.Low ? 0.35f : 0;
        }

        void DoAction(string key)
        {
            switch (key)
            {
                case "CLEAR": Remember(); world.Clear(); break;
                case "#RESET": Remember(); world.Clear(); world.ClearAir(); world.Sun = World.SunLevel.Off; speed = 0; running = true; break;
                case "#SUN": Remember(); world.Sun = (World.SunLevel)(((int)world.Sun + 1) % 3); break;
                case "#SHAPE": shape = (Shape)(((int)shape + 1) % 5); CancelShape(); break;
                case "#PRESET": LoadPreset(preset + 1); break;
                case "#VIEW": view = (View)(((int)view + 1) % 3); break;
                case "#SIDE": Remember(); world.SidesOpen = !world.SidesOpen; break;
                case "#PEN": pen = (pen + 1) % PenSizes.Length; break;
                case "#SPEED": speed = (speed + 1) % Speeds.Length; break;
                case "#START": running = !running; break;
                case "#UNDO": TimeTravel(true); break;
                case "#REDO": TimeTravel(false); break;
                case "#SOUND":
                    SetVolume((Volume)(((int)volume + 1) % 3));
                    PlayerPrefs.SetInt("volume", (int)volume);
                    break;
                case "SAVE": OpenPicker(Picker.Save); break;
                case "LOAD": OpenPicker(Picker.Load); break;
            }
        }

        void LoadPreset(int index)
        {
            int n = Presets.Names.Length;
            preset = ((index % n) + n) % n;
            CancelShape();
            if (Time.unscaledTime - presetTime > PresetBrowseTime) Remember();
            presetTime = Time.unscaledTime;
            Presets.Load(world, preset);
            running = true;
            Flash((preset + 1) + "/" + n + " " + Presets.Names[preset], 3);
        }

        void Flash(string text, float seconds = 1.2f)
        {
            flashText = text;
            flashUntil = Time.unscaledTime + seconds;
        }
    }
}
