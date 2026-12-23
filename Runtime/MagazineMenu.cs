using System;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using U = UnityEngine.Object;
using static T72B1985Mod.MagazinePlan;

namespace T72B1985Mod
{
    // A modal in the front end only. Draft edits never touch a live unit.
    internal sealed class MagazineMenu : MonoBehaviour
    {
        static MagazineMenu current;
        static float next;
        static int failedScene = -1;
        static readonly Color field = C(21, 29, 31), edge = C(54, 67, 65), row = C(31, 42, 43), pale = C(241, 244, 234), quiet = C(173, 189, 182), active = C(243, 191, 94), ink = C(18, 26, 26), empty = C(54, 66, 64);
        static readonly Color[] colors =
        {
            C(241, 192, 105),
            C(142, 204, 184),
            C(201, 214, 221),
            C(194, 169, 228)
        };
        static readonly int[] steps =
        {
            -5,
            -1,
            1,
            5
        };
        static Color C(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);
        Settings draft;
        GameObject launch, veil, content;
        Font font;
        bool cn, ownFont;
        Button preset, custom, clear, copy, switchAmmo, switchSpawn;
        int[, ] replacement;
        bool showingChances;
        GameObject ammoPanel, chancesPanel;
        readonly Text[, ] rates = new Text[PlatoonPlan.Keys.Length, 2];
        readonly Button[] picks = new Button[All.Length];
        readonly Button[, ] adjust = new Button[All.Length, steps.Length];
        readonly Text[] totals = new Text[All.Length], ready = new Text[All.Length], spare = new Text[All.Length];
        readonly Image[] readyBar = new Image[ReadyCapacity], spareBar = new Image[Capacity - ReadyCapacity];
        Text total, first, info, readyCount, spareCount, notice, help;
        bool IsFree => draft.Mode == "custom";

        string W(string zh, string en) => cn ? zh : en;
        string Family(int i) => cn ? new[]
        {
            "穿甲弹",
            "破甲弹",
            "高爆弹",
            "炮射导弹"
        }[i] : Names[i];
        static int Group(string id) => Array.FindIndex(Families, f => f.Contains(id));
        internal static void Poll()
        {
            if (current || Time.unscaledTime < next)
                return;
            next = Time.unscaledTime + .6f;
            var scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.handle == failedScene || !scene.name.StartsWith("MainMenu", StringComparison.Ordinal) || !EventSystem.current)
                return;
            var root = new GameObject("T72B1985_Loadout", typeof(RectTransform))
            {
                layer = 5
            };
            try
            {
                current = root.AddComponent<MagazineMenu>();
                current.Create();
            }
            catch (Exception e)
            {
                failedScene = scene.handle;
                U.Destroy(root);
                MelonLogger.Error("[T72B1985] [UI] " + e);
            }
        }

        void OnDestroy()
        {
            if (ownFont && font)
                U.Destroy(font);
            if (current == this)
                current = null;
        }

        void Update()
        {
            if (!launch)
                return;
            if (SceneManager.GetActiveScene() != gameObject.scene)
            {
                gameObject.SetActive(false);
                U.Destroy(gameObject);
                return;
            }

            if (Input.GetKeyDown(KeyCode.F7) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                if (veil && veil.activeSelf)
                    Close();
                else
                    Open();
            }
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = (RectTransform)(new GameObject(name, typeof(RectTransform))
            {
                layer = 5
            }

            ).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        static Image Panel(Transform p, string name, float x, float y, float w, float h, Color c, bool blocks = false)
        {
            var r = Box(p, name, x, y, w, h);
            var g = r.gameObject.AddComponent<Image>();
            g.color = c;
            g.raycastTarget = blocks;
            return g;
        }

        Text Label(Transform p, string value, float x, float y, float w, float h, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Box(p, "Label", x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font;
            t.text = value;
            t.fontSize = size;
            t.color = c;
            t.raycastTarget = false;
            t.alignment = align;
            t.supportRichText = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Math.Max(11, size - 4);
            t.resizeTextMaxSize = size;
            return t;
        }

        Button Key(Transform p, string name, string value, float x, float y, float w, float h, Action click, int size = 19, bool lit = false)
        {
            var bg = Panel(p, name, x, y, w, h, edge, true);
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.navigation = new Navigation
            {
                mode = Navigation.Mode.None
            };
            var cs = b.colors;
            cs.normalColor = Color.white;
            cs.highlightedColor = C(222, 231, 223);
            cs.pressedColor = C(169, 195, 177);
            cs.selectedColor = Color.white;
            cs.disabledColor = C(117, 124, 120);
            cs.fadeDuration = .07f;
            b.colors = cs;
            Label(bg.transform, value, 3, 0, w - 6, h, size, pale, TextAnchor.MiddleCenter);
            b.onClick.AddListener(() => click());
            Lit(b, lit ? active : edge, lit);
            return b;
        }

        static void Lit(Button button, Color bg, bool dark)
        {
            button.targetGraphic.color = bg;
            button.transform.GetChild(0).GetComponent<Text>().color = dark ? ink : pale;
        }

        void Create()
        {
            var cv = gameObject.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 25000;
            var scale = gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920, 1080);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            var os = Font.GetOSInstalledFontNames();
            var names = new[]
            {
                "Microsoft YaHei UI",
                "Microsoft YaHei",
                "DengXian",
                "Noto Sans CJK SC",
                "SimHei",
                "SimSun"
            };
            string chosen = names.FirstOrDefault(n => os.Contains(n));
            cn = chosen != null;
            if (!cn)
                chosen = os.Contains("Arial") ? "Arial" : null;
            if (chosen != null)
            {
                font = Font.CreateDynamicFontFromOSFont(chosen, 24);
                ownFont = font;
            }

            if (!font)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                cn = false;
            }

            var launcher = Key(transform, "Open", "T-72B 1985/1989    " + W("设置", "SETTINGS"), 0, 0, 309, 48, Open, 20);
            var rt = (RectTransform)launcher.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-38, -36);
            Panel(rt, "Tag", 0, 0, 5, 48, active);
            Lit(launcher, C(26, 37, 38, 241), false);
            launch = launcher.gameObject;
            MelonLogger.Msg("[T72B1985] [UI] loadout ready " + (cn ? "zh" : "en"));
        }

        void Open()
        {
            draft = Read();
            replacement = ReplacementSettings.Read();
            bool corrected = new MagazinePlan(draft).Fallback;
            draft.Mode = Normalize(draft.Mode) == "CUSTOM" ? "custom" : "preset";
            for (int i = 0; i < Families.Length; i++)
            {
                var id = Normalize(draft.Selected[i]);
                draft.Selected[i] = Families[i].Contains(id) ? id : Families[i][0];
            }

            if (draft.Custom.Any(n => n < 0) || draft.Custom.Sum(n => (long)n) > Capacity)
            {
                draft.Custom = new Settings().Custom;
                if (IsFree)
                {
                    draft.Mode = "preset";
                    corrected = true;
                }
            }

            if (!veil)
                Build();
            launch.SetActive(false);
            veil.SetActive(true);
            Page(false);
            if (corrected)
                notice.text = W("已载入有效预设，保存后替换无效配置。", "Invalid settings. Save to replace them with this valid preset.");
        }

        void Close()
        {
            veil.SetActive(false);
            launch.SetActive(true);
            draft = null;
            replacement = null;
        }

        void Apply()
        {
            try
            {
                PairPreferences.Save(draft, replacement);
                Close();
            }
            catch (Exception e)
            {
                notice.text = W("保存失败，请检查配置文件写入权限。", "Could not save. Check file permissions.");
                MelonLogger.Error("[T72B1985] [UI] " + e);
            }
        }

        void Build()
        {
            var back = Panel(transform, "Modal", 0, 0, 0, 0, C(5, 10, 12, 197), true);
            veil = back.gameObject;
            var screen = back.rectTransform;
            screen.anchorMin = Vector2.zero;
            screen.anchorMax = Vector2.one;
            screen.offsetMin = screen.offsetMax = Vector2.zero;
            var p = Panel(screen, "Magazine", 0, 0, 1360, 940, field, true).rectTransform;
            p.anchorMin = p.anchorMax = p.pivot = Vector2.one * .5f;
            p.anchoredPosition = Vector2.zero;
            Panel(p, "Top", 0, 0, 1360, 4, active);
            Label(p, "T-72B 1985/1989", 38, 21, 361, 50, 34, pale);
            switchAmmo = Key(p, "Loadout", W("主炮弹药", "LOADOUT"), 417, 25, 202, 48, () => Page(false), 21);
            switchSpawn = Key(p, "Spawn", W("任务替换", "REPLACEMENT"), 626, 25, 231, 48, () => Page(true), 21);
            help = Label(p, "", 40, 75, 1271, 39, 19, quiet);
            Panel(p, "Divider", 40, 123, 1280, 1, edge);
            var card = p;
            p = Box(card, "Ammunition", 0, 0, 1360, 840);
            ammoPanel = p.gameObject;
            preset = Key(p, "Preset", W("预设", "Preset"), 985, 25, 155, 48, () =>
            {
                draft.Mode = "preset";
                Refresh();
            }, 21);
            custom = Key(p, "Custom", W("自定义", "Custom"), 1145, 25, 175, 48, () =>
            {
                draft.Mode = "custom";
                Refresh();
            }, 21);
            void Heading(string zh, string en, float x, float w) => Label(p, W(zh, en), x, 133, w, 42, 17, quiet, TextAnchor.MiddleCenter);
            Heading("类别", "TYPE", 42, 141);
            Heading("型号", "ROUND", 190, 180);
            Heading("携带数量", "QUANTITY", 389, 254);
            Heading("待发", "READY", 648, 80);
            Heading("备用", "STOWED", 732, 92);
            int n = 0;
            for (int family = 0; family < Families.Length; family++)
            {
                var ids = Families[family];
                float y = 178 + n * 51 + family * 9;
                var accent = colors[family];
                float h = ids.Length * 51 - 4;
                Panel(p, "Group", 40, y, 143, h, row);
                Panel(p, "Code", 40, y, 4, h, accent);
                Label(p, Family(family), 46, y, 137, h, 20, accent, TextAnchor.MiddleCenter);
                foreach (var id in ids)
                {
                    int i = n++, f = family;
                    picks[i] = Key(p, "Pick " + id, id, 189, y, 180, 47, () =>
                    {
                        draft.Selected[f] = id;
                        Refresh();
                    }, 22);
                    Panel(p, "Counts", 374, y, 450, 47, row);
                    totals[i] = Label(p, "", 475, y, 81, 47, 23, pale, TextAnchor.MiddleCenter);
                    ready[i] = Label(p, "", 648, y, 80, 47, 20, quiet, TextAnchor.MiddleCenter);
                    spare[i] = Label(p, "", 732, y, 92, 47, 20, quiet, TextAnchor.MiddleCenter);
                    for (int j = 0; j < steps.Length; j++)
                    {
                        int step = steps[j];
                        float x = j < 2 ? 383 + 48 * j : 558 + 48 * (j - 2);
                        var label = step > 0 ? "+" + step : step.ToString();
                        adjust[i, j] = Key(p, id + " " + label, label, x, y + 4, 42, 39, () =>
                        {
                            draft.Custom[i] = Mathf.Clamp(draft.Custom[i] + step, 0, Capacity - draft.Custom.Sum() + draft.Custom[i]);
                            Refresh();
                        }, 19);
                    }

                    y += 51;
                }
            }

            Panel(p, "Plan", 855, 154, 465, 660, row);
            Label(p, W("总携弹量", "TOTAL ROUNDS"), 884, 177, 396, 36, 19, quiet);
            total = Label(p, "", 882, 209, 393, 76, 49, pale);
            first = Label(p, "", 885, 283, 408, 40, 22, active);
            Panel(p, "Line", 884, 340, 405, 1, edge);
            readyCount = Label(p, "", 885, 357, 410, 38, 21, pale);
            spareCount = Label(p, "", 885, 452, 410, 38, 21, pale);
            void Strip(Image[] bar, float y)
            {
                float step = 405f / bar.Length;
                for (int i = 0; i < bar.Length; i++)
                    bar[i] = Panel(p, "Cell", 885 + i * step, y, step - 3, 31, empty);
            }

            Strip(readyBar, 405);
            Strip(spareBar, 499);
            info = Label(p, "", 885, 548, 404, 67, 18, quiet);
            Panel(p, "Line", 884, 629, 405, 1, edge);
            Label(p, W("选中主炮后，按 Q 选择下一发。轮盘用空后，在 Q 菜单里从备用架补弹。", "Select the main gun and press Q to queue a round. Use Q to restock the carousel from the reserves."), 885, 636, 403, 108, 19, pale);
            copy = Key(p, "Copy", W("从预设填入", "Copy preset"), 885, 749, 230, 45, () =>
            {
                draft.Custom = new int[All.Length];
                for (int i = 0; i < Families.Length; i++)
                    draft.Custom[Array.IndexOf(All, draft.Selected[i])] = DefaultCounts[i];
                Refresh();
            });
            clear = Key(p, "Clear", W("全部清空", "Clear all"), 1126, 749, 164, 45, () =>
            {
                draft.Custom = new int[All.Length];
                Refresh();
            });
            Label(p, W("两款车各有独立的轮盘与备用弹架。", "Each vehicle has its own carousel and reserves."), 885, 749, 407, 45, 19, quiet).gameObject.name = "PresetHelp";
            content = p.gameObject;
            p = card;
            BuildReplacements(p);
            Panel(p, "Divider", 40, 840, 1280, 1, edge);
            Key(p, "Reset", W("恢复默认", "Defaults"), 40, 861, 154, 54, () =>
            {
                if (showingChances)
                    SetAllChances(PlatoonPlan.DefaultChance);
                else
                {
                    draft = new Settings();
                    Refresh();
                }
            });
            notice = Label(p, "", 222, 861, 715, 54, 18, quiet);
            Key(p, "Cancel", W("取消", "Cancel"), 951, 861, 150, 54, Close, 20);
            Key(p, "Save", W("保存配置", "Save settings"), 1112, 861, 208, 54, Apply, 21, true);
        }

        void SetAllChances(int value)
        {
            for (int n = 0; n < replacement.GetLength(0); n++)
                for (int col = 0; col < replacement.GetLength(1); col++)
                    replacement[n, col] = value;
            PaintChances();
        }

        void BuildReplacements(RectTransform p)
        {
            chancesPanel = Box(p, "Replacements", 0, 0, 1360, 840).gameObject;
            var r = chancesPanel.transform;
            Key(r, "DisableAll", W("全部关闭", "All off"), 1145, 25, 175, 48, () => SetAllChances(0), 21);
            Label(r, W("原版车辆", "BASE VEHICLE"), 55, 143, 300, 40, 18, quiet);
            for (int col = 0; col < 2; col++)
            {
                float x = 361 + 488 * col;
                Panel(r, "Accent", x, 147, 5, 28, colors[col]);
                Label(r, VehicleVariant.Both[col].Display, x + 16, 140, 255, 40, 24, colors[col]);
                Label(r, W("替换概率", "CHANCE"), x + 279, 140, 170, 40, 17, quiet, TextAnchor.MiddleRight);
            }

            for (int n = 0; n < PlatoonPlan.Keys.Length; n++)
            {
                int index = n;
                float y = 192 + n * 91;
                Panel(r, "Source", 40, y, 1280, 82, n % 2 == 0 ? row : C(26, 36, 37));
                y += 7;
                Label(r, PlatoonPlan.Labels[n], 55, y + 3, 300, 38, 23, pale);
                Label(r, PlatoonPlan.Keys[n], 56, y + 35, 285, 25, 15, quiet);
                for (int col = 0; col < 2; col++)
                {
                    int which = col;
                    float x = 361 + 488 * col;
                    string prefix = PlatoonPlan.Keys[n] + " " + VehicleVariant.Both[col].Year + " ";
                    void Change(int value)
                    {
                        replacement[index, which] = PlatoonPlan.Clamp(value);
                        PaintChances();
                    }

                    Key(r, prefix + "Off", W("关", "Off"), x, y + 10, 59, 48, () => Change(0), 18);
                    Key(r, prefix + "-10", "-10", x + 66, y + 10, 55, 48, () => Change(replacement[index, which] - 10));
                    Key(r, prefix + "-1", "-1", x + 128, y + 10, 47, 48, () => Change(replacement[index, which] - 1));
                    rates[n, col] = Label(r, "", x + 178, y + 6, 86, 54, 24, quiet, TextAnchor.MiddleCenter);
                    Key(r, prefix + "+1", "+1", x + 267, y + 10, 47, 48, () => Change(replacement[index, which] + 1));
                    Key(r, prefix + "+10", "+10", x + 321, y + 10, 55, 48, () => Change(replacement[index, which] + 10));
                    Key(r, prefix + "Max", "100", x + 383, y + 10, 66, 48, () => Change(100));
                }
            }

            Panel(r, "Reserved", 40, 661, 1280, 58, C(36, 46, 46));
            Panel(r, "Accent", 40, 661, 5, 58, colors[1]);
            Label(r, W("T-72M 和 T-72M1 不参与替换。装有 B3A 时，这两款车由 B3A 的设置决定。", "T-72M and T-72M1 are excluded. If B3A is installed, its own settings apply to those two models."), 59, 667, 1240, 46, 21, pale);
            Label(r, W("两列均为 100% 时，同排至少有两辆符合条件的车就会各出一个年份。其余车辆随机分配。", "At 100% in both columns, two or more eligible vehicles in a platoon guarantee both years. Remaining slots are random."), 48, 735, 1262, 40, 20, pale);
            Label(r, W("两列独立抽取。同时选中时先补齐排里缺少的年份，再等概率分配。两列都关时保留原车。", "Each column rolls separately. If both succeed, a missing year takes priority, then each has an equal chance. Both off keeps the original."), 48, 779, 1262, 44, 18, quiet);
        }

        void PaintChances()
        {
            int enabled = 0;
            for (int n = 0; n < PlatoonPlan.Keys.Length; n++)
            {
                if (PlatoonPlan.Has(replacement, n))
                    enabled++;
                for (int c = 0; c < 2; c++)
                {
                    int chance = replacement[n, c];
                    rates[n, c].text = chance + "%";
                    rates[n, c].color = chance == 0 ? quiet : colors[c];
                }
            }

            notice.text = enabled == 0 ? W("自动替换已关闭。两型仍可分别选择。", "Auto replacement is off. Both models are still selectable.") : W("已为 " + enabled + " 种原版车辆设置替换。", "Replacement configured for " + enabled + " base vehicle types.");
        }

        void Page(bool show)
        {
            showingChances = show;
            chancesPanel.SetActive(show);
            ammoPanel.SetActive(!show);
            Lit(switchAmmo, show ? edge : active, !show);
            Lit(switchSpawn, show ? active : edge, show);
            if (show)
            {
                help.text = W("不改变展示场。已指定的 T-72B 1985、1989 和 B3A 保留原选择。", "Showcase and direct choices of T-72B 1985, 1989 and B3A stay unchanged.");
                PaintChances();
            }
            else
                Refresh();
        }

        void Refresh()
        {
            var plan = new MagazinePlan(draft);
            int readyTotal = plan.Layout[0].Length;
            total.text = plan.Total + " / " + Capacity;
            first.text = plan.Total == 0 ? W("空膛", "Empty breech") : W("首发    ", "First round    ") + plan.Types[plan.Layout[0][0]];
            readyCount.text = W("待发（含膛内）", "Ready incl. chamber") + "     " + readyTotal + " / " + ReadyCapacity;
            spareCount.text = W("备用架", "Reserves") + "     " + (plan.Total - readyTotal) + " / " + spareBar.Length;
            info.text = W("前湿式架   ", "Front wet    ") + plan.Layout[1].Length + W("      后湿式架   ", "     Rear wet    ") + plan.Layout[2].Length + "\n" + W("车体散装   ", "Hull    ") + plan.Layout[3].Length + W("         其余备用   ", "           Other    ") + plan.Layout[4].Length;
            notice.text = plan.Total == 0 ? W("当前未携带主炮弹药，副武器不受影响。", "No main gun rounds. Other weapons are unaffected.") : W("两型共用此配置。保存后下次生成时生效。", "Both models use this loadout on their next spawn.");
            help.text = IsFree ? W("用加减键混装各型号。总量不超过 45 发，可以少装或空车。", "Mix variants with the controls. You may take fewer than 45 rounds or none.") : W("点击型号切换。穿甲弹 22 发，破甲弹 8 发，高爆弹 11 发，炮射导弹 4 发。", "Select a variant in each class. Fixed split of 22 / 8 / 11 / 4 rounds.");
            Lit(preset, IsFree ? edge : active, !IsFree);
            Lit(custom, IsFree ? active : edge, IsFree);
            clear.gameObject.SetActive(IsFree);
            copy.gameObject.SetActive(IsFree);
            content.transform.Find("PresetHelp").gameObject.SetActive(!IsFree);
            for (int i = 0; i < All.Length; i++)
            {
                int f = Group(All[i]), idx = Array.IndexOf(plan.Types, All[i]);
                int n = idx < 0 ? 0 : plan.Counts[idx], r = plan.Layout[0].Count(v => v == idx);
                totals[i].text = n.ToString();
                ready[i].text = r.ToString();
                spare[i].text = (n - r).ToString();
                totals[i].color = n > 0 ? colors[f] : quiet;
                bool on = !IsFree && draft.Selected[f] == All[i];
                Lit(picks[i], on ? colors[f] : IsFree ? row : edge, on);
                picks[i].targetGraphic.raycastTarget = !IsFree;
                for (int j = 0; j < steps.Length; j++)
                {
                    var b = adjust[i, j];
                    b.gameObject.SetActive(IsFree);
                    b.interactable = steps[j] < 0 ? n > 0 : plan.Total < Capacity;
                }
            }

            void Fill(Image[] cells, int[] ids)
            {
                for (int i = 0; i < cells.Length; i++)
                    cells[i].color = i < ids.Length ? colors[Group(plan.Types[ids[i]])] : empty;
            }

            Fill(readyBar, plan.Layout[0]);
            Fill(spareBar, plan.Layout.Skip(1).SelectMany(a => a).ToArray());
        }
    }
}
