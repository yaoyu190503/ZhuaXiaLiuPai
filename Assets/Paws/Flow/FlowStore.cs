using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Paws.Core;

namespace Paws.Flow
{
    [Serializable]
    public sealed class PlayerProfile
    {
        public string Name = ""; public string AnimalId = "";
        /// <summary>自定义角色的打扮。旧存档没有这一项，读出来就是本来的样子。</summary>
        public AnimalLook Look = new AnimalLook();
        /// <summary>选角色界面选好的，抄进来。</summary>
        public void Take(RolePage.Role r) { Name = r.Name; AnimalId = r.Animal; Look = r.Look; }
        /// <summary>昵称和动物都定过，才算第一次设置完成。</summary>
        public bool Done;
    }

    /// <summary>
    /// 本机存档，两个 JSON 文件分开存，坏一个不影响另一个。
    /// 读到坏文件：把它改名成 .bak 留底，恢复默认，并在 Warning 里写一句给玩家看的话。
    /// </summary>
    public sealed class FlowStore
    {
        readonly string dir;
        public PlayerProfile Profile { get; private set; } = new PlayerProfile();
        public string Warning { get; private set; } = "";
        /// <summary>第一次打开游戏用哪种语言，由外面按这台电脑的系统语言告诉我。</summary>
        public string FirstLanguage = Lang.Chinese;
        /// <summary>自动检查用：不管存档里是什么，都用这一种。</summary>
        public string OnlyLanguage;
        public string ProfilePath => Path.Combine(dir, "profile.json");
        public string SettingsPath => Path.Combine(dir, "settings.json");
        public FlowStore(string folder) { dir = folder; }

        public void Load()
        {
            Warning = ""; var broken = new List<string>(); var set = Read<GameSettings>(SettingsPath, broken);
            if (!Lang.Has(set.Language)) set.Language = File.Exists(SettingsPath) ? Lang.Chinese : FirstLanguage;   // 加语言以前的旧存档都是中文玩家的
            if (OnlyLanguage != null) set.Language = OnlyLanguage; GameSettings.Apply(set); Profile = Read<PlayerProfile>(ProfilePath, broken);
            foreach (string path in broken) Warning += (Warning == "" ? "" : "\n") + Lang.F(path == ProfilePath ? /*zh*/"个人资料文件损坏了，已恢复默认。旧文件留在 {0}。" : /*zh*/"设置文件损坏了，已恢复默认。旧文件留在 {0}。", Path.GetFileName(path) + ".bak");
            var name = Nickname.Check(Profile.Name); bool known = false;
            foreach (var a in AnimalCatalog.All) known |= a.Id == Profile.AnimalId;
            Profile.Done = Profile.Done && name.Ok && known;
            Profile.Name = name.Ok && !name.UsedDefault ? name.Name : ""; if (!known) Profile.AnimalId = AnimalCatalog.All[0].Id; Profile.Look = AnimalLook.Clean(Profile.Look);
        }

        public void SaveProfile() => Write(ProfilePath, Profile);
        public void SaveSettings() => Write(SettingsPath, GameSettings.Current);

        T Read<T>(string path, List<string> broken) where T : class, new()
        {
            try
            {
                if (!File.Exists(path)) return new T();
                var t = JsonUtility.FromJson<T>(File.ReadAllText(path)); if (t != null) return t;
            }
            catch (Exception e) { Debug.LogWarning("读存档出错 " + path + "：" + e.Message); }
            try { File.Copy(path, path + ".bak", true); File.Delete(path); } catch (Exception e) { Debug.LogWarning("坏存档没能改名：" + e.Message); }
            broken.Add(path); return new T();
        }

        void Write(string path, object data)
        {
            try
            {
                Directory.CreateDirectory(dir); string tmp = path + ".tmp"; File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (Exception e) { Warning = Lang.T("没能存到硬盘，这次的改动重启后会丢。"); Debug.LogWarning("写存档出错 " + path + "：" + e.Message); }
        }
    }
}
