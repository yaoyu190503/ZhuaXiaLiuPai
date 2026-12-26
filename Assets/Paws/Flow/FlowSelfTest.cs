#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Paws.Core;

namespace Paws.Flow
{
    /// <summary>
    /// 只在开发版里有。用 -flowSelfTest 文件夹 启动程序，会用模拟的鼠标和键盘把整套流程走一遍，
    /// 截图和结果写进那个文件夹，然后自己退出。存档也写在那里。
    /// </summary>
    public sealed class FlowSelfTest : MonoBehaviour
    {
        public string Out; FlowApp app; Keyboard keys; Mouse mouse; int errors; string log = ""; float worst; bool watch;
        void Update() { if (watch) worst = Mathf.Max(worst, Time.unscaledDeltaTime * 1000); }
        public static string Folder() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-flowSelfTest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        void Start()
        {
            Directory.CreateDirectory(Out); app = FlowRunner.Ensure(); InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // 用自己的虚拟键盘和鼠标：真键盘在窗口失去焦点时会被停用，别的窗口一抢焦点，模拟按键就全没反应
            foreach (var d in InputSystem.devices.Where(d => d is Mouse || d is Keyboard).ToList()) InputSystem.DisableDevice(d); keys = InputSystem.AddDevice<Keyboard>("SelfTestKeys"); mouse = InputSystem.AddDevice<Mouse>("SelfTestMouse"); keys.MakeCurrent(); mouse.MakeCurrent();
            Application.logMessageReceived += (m, st, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; Say("报错 " + m + "\n" + st); } }; StartCoroutine(Guard());
        }
        void Say(string s) { log += Time.realtimeSinceStartup.ToString("0.0") + " " + s + "\n"; File.WriteAllText(Path.Combine(Out, "result.txt"), log); }
        IEnumerator Guard() { StartCoroutine(Walk()); yield return new WaitForSecondsRealtime(240); Say("超时，停在 " + (app.Page != null ? app.Page.GetType().Name : "牌桌")); Application.Quit(3); }

        IEnumerator Shot(string n) { yield return new WaitForSecondsRealtime(.35f); ScreenCapture.CaptureScreenshot(Path.Combine(Out, n + ".png")); yield return new WaitForSecondsRealtime(.25f); }
        IEnumerator Key(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return null; yield return null; InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return null; yield return null; }
        IEnumerator Click(string n)
        {
            PawsButton b = null; float t = 0; while ((b = app.Reachable().OfType<PawsButton>().FirstOrDefault(x => x.name == n)) == null && (t += Time.unscaledDeltaTime) < 45) yield return null;
            if (b == null) { Say("失败：找不到能点的按钮 " + n); errors++; yield break; }
            Vector2 p = b.transform.position; void Put(bool down) { var m = new MouseState { position = p }; if (down) m = m.WithButton(MouseButton.Left); InputSystem.QueueStateEvent(mouse, m); }
            Put(false); yield return null; yield return null; Put(true); yield return null; yield return null; Put(false); yield return null; yield return null; yield return null;
        }
        IEnumerator Drag(Vector2 from, float dx)
        {
            void Put(float x, bool down) { var m = new MouseState { position = from + new Vector2(x, 0) }; if (down) m = m.WithButton(MouseButton.Left); InputSystem.QueueStateEvent(mouse, m); }
            Put(0, false); yield return null; yield return null; Put(0, true); yield return null; for (int i = 1; i <= 13; i++) { Put(dx * i / 13, true); yield return null; } Put(dx, false); yield return null; yield return null;
        }
        void Expect(string what, bool ok) { if (!ok) errors++; Say((ok ? "通过 " : "失败 ") + what); }
        IEnumerator WaitFor(string what, Func<bool> ok, float sec) { float t = 0; while (!ok() && (t += Time.unscaledDeltaTime) < sec) yield return null; Expect(what, ok()); }
        bool On<T>() where T : Page => app.Page is T;
        GameObject Focus => UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;

        static UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset Rp() => (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        IEnumerator Walk()
        {
            yield return WaitFor("启动页", On<SplashPage>, 10); yield return Shot("01_启动"); yield return Click("Btn_进店"); Expect("鼠标点进昵称页", On<NamePage>()); Expect("昵称框自动得到焦点", Focus != null && Focus.GetComponent<InputField>() != null);
            if (Environment.GetCommandLineArgs().Contains("-flowTyping")) { Say("等待窗口消息打字"); var f = app.PageLayer.GetComponentInChildren<InputField>(); yield return WaitFor("收到打字", () => f.text.Length >= 4, 25); yield return new WaitForSecondsRealtime(.5f); Say("打出来的是 " + f.text); yield return WaitFor("输入框里按回车进下一页", On<RolePage>, 10); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("Esc 返回昵称页", On<NamePage>()); }
            app.PageLayer.GetComponentInChildren<InputField>().text = "夜猫🐾子"; yield return Shot("02_昵称"); yield return Click("Next"); Expect("选角色页", On<RolePage>());
            yield return Key(UnityEngine.InputSystem.Key.Tab); Expect("Tab 能选中按钮", Focus != null); yield return WaitFor("选角色页的预览算好了", () => !app.Page.Preview.Working, 8); yield return Shot("03_选角色_键盘焦点"); yield return Click("Face_otter"); Expect("点头像就换成它", app.Page.Preview.AnimalId == "otter"); yield return Click("Dress"); Expect("从选角色进自定义外观", On<MakeoverPage>()); yield return WaitFor("预览算好了", () => !app.Page.Preview.Working, 8); yield return Shot("03_自定义角色");
            yield return Click("hat_2"); yield return Click("earring_1"); yield return Click("glasses_1"); yield return Click("neck_2"); yield return Shot("03_戴帽子眼镜"); yield return Click("Tab1"); worst = 0; watch = true;
            foreach (var sl in app.PageLayer.GetComponentsInChildren<Slider>()) { var at = (RectTransform)sl.transform; float wide = at.rect.width * at.lossyScale.x; yield return Drag((Vector2)at.position, wide * .45f); } yield return WaitFor("拖完滑条，预览跟上了", () => !app.Page.Preview.Working, 8); watch = false; var now = ((MakeoverPage)app.Page).Current; Expect("眼睛鼻子耳朵都变大 " + now.Eyes + " " + now.Nose + " " + now.Ears, now.Eyes > 1.1f && now.Nose > 1.2f && now.Ears > 1.1f); Expect("拖滑条时最长一帧 " + worst.ToString("0") + " 毫秒", worst < 250); yield return Shot("03_五官");
            yield return Click("Tab2"); yield return Click("outfit_8"); yield return Shot("03_不穿衣服"); yield return Click("outfit_5"); yield return Click("cloth_7"); yield return Shot("03_衣服"); yield return Click("Tab3"); yield return Click("fur_14"); yield return Shot("03_毛色"); app.PageLayer.GetComponentInChildren<InputField>().text = "夜猫子"; yield return Click("Done"); Expect("打扮完回到选角色页", On<RolePage>()); yield return Shot("03_打扮完"); yield return Click("Ok"); Expect("主菜单，自定义页里改的名字也存了：" + app.Me.Name, On<MenuPage>() && app.Me.Name == "夜猫子"); Expect("打扮存下来了", app.Me.Look.Hat == "fedora" && app.Me.Look.Outfit == "vest"); yield return WaitFor("主菜单的预览算好了", () => !app.Page.Preview.Working, 8); yield return Shot("04_主菜单");
            var pv = app.Page.Preview; Expect("主菜单有 3D 预览", pv != null && GameObject.Find("AnimalPreviewStage") != null); float yaw = pv.Yaw; yield return Drag(((RectTransform)app.PageLayer.GetComponentInChildren<DragPad>().transform).position, 260); Expect("拖动转身 " + yaw.ToString("0") + " → " + pv.Yaw.ToString("0"), Mathf.Abs(pv.Yaw - yaw) > 40); yield return Shot("04_拖动转身后");
            yield return Click("Btn_玩法介绍"); Expect("主菜单打开玩法介绍", On<CardsPage>()); yield return Shot("04_玩法介绍_每种牌"); yield return Click("GuideKeys"); Expect("切到怎么操作", On<HelpPage>()); yield return Click("GuideRules"); Expect("切到出牌规则", On<RulesPage>()); yield return Shot("04_玩法介绍_规则"); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("回到主菜单", On<MenuPage>() && !app.DialogOpen);
            yield return Click("Btn_开一局"); yield return Shot("04_开一局"); yield return Click("Btn_怎么操作"); Expect("开一局能打开怎么操作", On<HelpPage>()); yield return Shot("04_怎么操作"); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("回到开一局", On<CreatePage>()); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("再按 Esc 回主菜单", On<MenuPage>());
            for (int i = 0; i < 3 && !(Focus != null && Focus.name == "Btn_输入房间码"); i++) yield return Key(UnityEngine.InputSystem.Key.DownArrow); Expect("方向键往下走", Focus != null && Focus.name == "Btn_输入房间码"); yield return Key(UnityEngine.InputSystem.Key.Enter); Expect("回车打开输入房间码", On<JoinPage>());
            yield return Click("Demo_BUSY44"); yield return Click("Join"); yield return new WaitForSecondsRealtime(1.4f); yield return Shot("05_加入出错"); Expect("出错后输入还在", app.JoinText == "BUSY44" && On<JoinPage>());
            var code = app.PageLayer.GetComponentInChildren<InputField>(); code.ActivateInputField(); yield return null; yield return null; code.MoveTextEnd(false); code.ProcessEvent(Event.KeyboardEvent("x")); code.ProcessEvent(Event.KeyboardEvent("escape")); code.DeactivateInputField(); yield return null; Expect("输入时按 Esc 不丢字：" + code.text, code.text == "BUSY44x" && app.JoinText == "BUSY44x");
            yield return Key(UnityEngine.InputSystem.Key.Escape); if (!On<MenuPage>()) yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("Esc 回主菜单", On<MenuPage>());
            yield return Click("Btn_设置"); int w = Screen.width; yield return Click("ResPrev"); yield return new WaitForSecondsRealtime(1f); Expect("分辨率 " + w + " → " + Screen.width, Screen.width == GameSettings.Current.Width && Screen.width != w); yield return Click("画质0"); Expect("低画质生效", Mathf.Abs(Rp().renderScale - .7f) < .01f && Rp().msaaSampleCount == 1); yield return Click("窗口1"); yield return new WaitForSecondsRealtime(1.2f); Expect("全屏生效", Screen.fullScreenMode == FullScreenMode.FullScreenWindow); yield return Click("窗口0"); yield return new WaitForSecondsRealtime(1.2f); Expect("回到窗口", Screen.fullScreenMode == FullScreenMode.Windowed); yield return Click("文字大小2"); yield return Shot("06_设置_大字"); yield return Click("文字大小1"); yield return Click("画质2"); yield return Click("ResNext"); yield return new WaitForSecondsRealtime(1f);
            yield return Click("Voice"); Expect("语音页，默认是关着的", On<VoicePage>() && GameSettings.Current.Voice == 0 && !Paws.Shared.PawsFactories.Voice.Live); yield return Click("Mode1"); yield return WaitFor("麦克风打开，听到说话", () => Paws.Shared.PawsFactories.Voice.Talking, 5); yield return WaitFor("预览里的嘴张开了", () => GameObject.Find("AnimalPreviewStage").GetComponentInChildren<Paws.Shared.ITalker>().Open > .4f, 4); yield return Shot("06_语音"); yield return Click("Mode0"); yield return new WaitForSecondsRealtime(.4f); Expect("关掉语音，麦克风也关了", !Paws.Shared.PawsFactories.Voice.Live); yield return Click("Back"); Expect("回到设置页", On<SettingsPage>()); yield return Click("Back");
            // 进大堂：走几步、转头、三个随时能按的键
            yield return Click("Btn_开一局"); yield return Click("Seats4"); yield return Click("Place_diner"); yield return Click("Go"); yield return WaitFor("推开门，进了大堂", () => app.AtHall && app.Page == null, 25); Expect("现在在大堂", GameObject.Find("Hall Camera") != null && GameObject.Find("AnimalPreviewStage") == null); yield return new WaitForSecondsRealtime(1); yield return Shot("07_大堂_刚进门");
            Transform eye = GameObject.Find("Hall Camera").transform; var from = eye.position; InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.W)); yield return new WaitForSecondsRealtime(.8f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return new WaitForSecondsRealtime(.4f); Expect("按 W 往前走了 " + (eye.position - from).magnitude.ToString("0.0") + " 米", (eye.position - from).magnitude > 1.1f);
            float turned = eye.eulerAngles.y; for (int i = 0; i < 20; i++) { InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(30, 0) }); yield return null; } yield return null; Expect("挪鼠标转头 " + Mathf.DeltaAngle(turned, eye.eulerAngles.y).ToString("0") + " 度", Mathf.DeltaAngle(turned, eye.eulerAngles.y) > 25); yield return Shot("07_大堂_转头");
            yield return Key(UnityEngine.InputSystem.Key.Tab); Expect("Tab 打开前台", On<DeskPage>()); yield return Shot("07_前台"); from = eye.position; InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.W)); yield return new WaitForSecondsRealtime(.4f); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return null; Expect("开着页面时不走动", (eye.position - from).magnitude < .05f); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("Esc 接着走", app.Walking);
            yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("再按 Esc 是大堂菜单", On<HallMenuPage>()); yield return Shot("07_大堂菜单"); yield return Click("Stay"); Expect("接着走", app.Walking);
            app.Rooms.Room.Bots = true; yield return Key(UnityEngine.InputSystem.Key.G); Expect("G 打开选游戏", On<GamePage>()); yield return Shot("07_选游戏"); yield return Click("Bots"); { int n = app.Rooms.Room.Players.Count; bool can = app.Reachable().OfType<PawsButton>().Any(b => b.name == "Go"); Expect("关掉补位，" + n + " 个人" + (can ? "能开" : "开不了"), !GameSettings.Current.Bots && can == n >= 4); } yield return Click("Bots"); yield return Click("Game_" + GameCatalog.Holdem); Expect("筹备中的开不了", !app.Reachable().Any(b => b.name == "Go")); yield return Click("Game_" + GameCatalog.Paws); yield return Click("Place_train"); Expect("换场景", GameSettings.Current.Place == "train"); yield return Key(UnityEngine.InputSystem.Key.Escape);
            yield return WaitFor("朋友陆续进来", () => app.Rooms.Room.Players.Count >= 4, 25); yield return new WaitForSecondsRealtime(1.5f); { worst = 0; watch = true; int frames = Time.frameCount; float t0 = Time.realtimeSinceStartup; for (float t = 0; t < 4; t += Time.unscaledDeltaTime) { InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(1800 * Time.unscaledDeltaTime, 0) }); yield return null; } watch = false; float ms = (Time.realtimeSinceStartup - t0) * 1000 / (Time.frameCount - frames); Expect("大堂里转一圈半，平均一帧 " + ms.ToString("0.0") + " 毫秒，最长 " + worst.ToString("0") + " 毫秒", ms < 20 && worst < 90); } yield return Shot("07_大堂_有人了");
            // 叫大家坐下，喊等一下，再叫一次
            yield return Key(UnityEngine.InputSystem.Key.G); yield return Click("Go"); yield return new WaitForSecondsRealtime(.5f); Expect("在数了，人还能走", app.Counting && app.Walking); yield return Shot("07_倒计时"); yield return Key(UnityEngine.InputSystem.Key.X); Expect("按 X 就停", !app.Counting && app.AtHall);
            yield return Key(UnityEngine.InputSystem.Key.G); yield return Click("Go"); yield return WaitFor("数完，牌桌载入", () => app.AtTable, 30); Expect("坐在夜行列车上", GameObject.Find("Train") != null && GameObject.Find("Diner") == null); Expect("大堂收走了", GameObject.Find("Hall Camera") == null); yield return new WaitForSecondsRealtime(3); yield return Shot("08_牌桌");
            yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("Esc 打开牌桌菜单", On<TableMenuPage>()); yield return Shot("09_牌桌菜单"); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("Esc 关上菜单", app.AtTable && app.Page == null); yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Click("Btn_怎么操作"); Expect("牌桌上能看怎么操作", On<HelpPage>()); yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("一路 Esc 回牌桌", app.AtTable && app.Page == null); yield return Key(UnityEngine.InputSystem.Key.Escape);
            yield return Click("End"); yield return WaitFor("结算页", On<ResultPage>, 20); yield return Shot("10_结算"); yield return Click("Again"); yield return WaitFor("打完一起回大堂", () => app.AtHall && app.Page == null && app.Rooms.Room.Phase == RoomPhase.Lobby, 25); yield return new WaitForSecondsRealtime(1); yield return Shot("10_又回大堂");
            yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Click("Leave"); yield return Shot("10_离开大酒店"); yield return Click("Btn_离开"); yield return WaitFor("离开后回主菜单", On<MenuPage>, 20); Expect("大堂收走了", GameObject.Find("Hall Camera") == null && app.Rooms.Room == null); yield return Click("Btn_开一局"); yield return Click("Seats6"); yield return Click("Place_hotel"); yield return Click("Solo"); yield return WaitFor("和电脑玩 6 人桌", () => app.AtTable, 20); Expect("坐在老酒店大厅", GameObject.Find("Hotel") != null); yield return new WaitForSecondsRealtime(2); yield return Shot("11_和电脑玩6人");
            yield return Key(UnityEngine.InputSystem.Key.Escape); yield return Click("Leave"); yield return Shot("12_离开确认"); yield return Click("Btn_离开"); yield return WaitFor("回主菜单", On<MenuPage>, 20);
            // 主菜单直接换动物；鼠标从上往下滑过五个按钮，一个一声
            string was = app.Me.AnimalId; yield return Click("AnimalNext"); Expect("点右箭头换了动物：" + was + " → " + app.Me.AnimalId, app.Me.AnimalId != was && On<MenuPage>()); yield return Shot("13_换一只动物"); yield return Click("AnimalPrev"); Expect("点左箭头换回来", app.Me.AnimalId == was);
            { yield return Click("Customize"); Expect("主菜单进选角色页", On<RolePage>()); yield return new WaitForSecondsRealtime(14); float slow = 0; worst = 0; watch = true; foreach (string id in new[] { "panda", "fox", "sheep", "frog", "bear", "rabbit", "cat" }) { yield return Click("Face_" + id); float at = 0; while (app.Page.Preview.Working && at < 5) { at += Time.unscaledDeltaTime; yield return null; } slow = Mathf.Max(slow, at); yield return new WaitForSecondsRealtime(.6f); } watch = false; Expect("备好以后连换七只，最慢等了 " + (slow * 1000).ToString("0") + " 毫秒，最长一帧 " + worst.ToString("0") + " 毫秒", slow < .1f && worst < 120 && app.Me.AnimalId == "cat"); yield return Click("AnimalNext"); yield return new WaitForSecondsRealtime(.02f); ScreenCapture.CaptureScreenshot(Path.Combine(Out, "13_翻牌中.png")); yield return new WaitForSecondsRealtime(.6f); yield return Click("AnimalPrev"); yield return new WaitForSecondsRealtime(.6f); yield return Shot("13_选角色"); yield return Key(UnityEngine.InputSystem.Key.Escape); Expect("Esc 回主菜单，选的还在", On<MenuPage>() && app.Me.AnimalId == "cat"); }
            // 换语言：点一下当场换，字和牌背都不留中文，再换回来
            foreach (string to in new[] { "en", "de", "zh" }) { yield return Click("Lang_" + to); yield return new WaitForSecondsRealtime(.3f); Expect("换成 " + to, Lang.Now == to && On<MenuPage>() && app.Page.Root.GetComponentsInChildren<Text>().Any(x => x.text == Lang.T("开一局"))); yield return Shot("14_主菜单_" + to); }
            Vector2 Mid(string n) => app.Reachable().OfType<PawsButton>().First(b => b.name == n).transform.position; void Slide(Vector2 p) => InputSystem.QueueStateEvent(mouse, new MouseState { position = p }); Vector2 top = Mid("Btn_输入房间码"), low = Mid("Btn_设置"); Slide(top + (top - low) * .3f); yield return new WaitForSecondsRealtime(.2f);
            GameSettings.Current.Volume = .2f; int pops = UiSounds.Pops; float heard = 0; var wave = new float[1024]; for (int i = 0; i <= 40; i++) { Slide(Vector2.Lerp(top, low, i / 40f)); yield return new WaitForSecondsRealtime(.02f); AudioListener.GetOutputData(wave, 0); foreach (float v in wave) heard = Mathf.Max(heard, Mathf.Abs(v)); } Expect("鼠标滑过五个按钮，啵了 " + (UiSounds.Pops - pops) + " 声，音量 " + heard.ToString("0.000"), UiSounds.Pops - pops == 5 && heard > .01f);
            Say("走完，问题数 " + errors); yield return new WaitForSecondsRealtime(.5f); Application.Quit(errors == 0 ? 0 : 2);
        }
    }
}
#endif
