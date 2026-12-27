# 爪下留牌 · Sleight of Paw

一群动物围着一张桌子打牌。你可以老老实实出牌，也可以借着抽烟、摸下巴，把牌偷偷藏到桌子底下。小心警长，他正盯着你。

![海边露台上的一桌牌](docs/cover.jpg)

- **4 到 6 人一桌**，和朋友联机；人不齐由电脑补位，一个人也能玩
- **酒店大堂**：大家先进同一个大堂，第一人称走来走去，说说话、照照镜子，坐到沙发上歇会儿，挑个游戏再一起玩（新做的，下一版发布，现在[用 Unity 打开](#用-unity-打开)就能走进去）
- **二十一点**：大堂里就有一桌，庄家是一头大象（也是下一版发布）
- **乌龙**：接同色、同数字或同功能的牌，先出完的赢；只剩一张时要抢着敲铃，忘了敲会被别人抓。2 到 6 人，在大堂的桌游大桌上开（也是下一版发布）
- **德州扑克**：2 到 6 人，不限注，五手见分晓。小盲 50、大盲 100，全押、分池、平分都算得清（也是下一版发布）
- **整晚同一份筹码**：每人进门领 10,000，在每张桌上一直带着走，左上角的积分板随时看得到谁还剩多少。只是游戏里的分数，不能换钱（也是下一版发布）
- **20 只动物**，帽子、衣服、毛色、五官都能改
- **4 个场景**：雨夜餐馆、夜行列车、海边露台、老酒店大厅
- **中文、英语、德语**，同桌可以各用各的
- 用 Unity 6.3 做的，还在开发中

| | |
|---|---|
| ![抓住了](docs/caught.jpg) | ![老酒店大厅](docs/hotel.jpg) |
| ![酒店大堂](docs/hall.jpg) | ![今晚玩什么](docs/start.jpg) |
| ![大象庄家](docs/twenty.jpg) | ![更衣镜](docs/mirror.jpg) |
| ![乌龙](docs/lastbell.jpg) | ![德州扑克](docs/holdem.jpg) |
| ![桌游大桌](docs/table.jpg) | |

**只想玩** → [直接玩](#直接玩)　|　**想看工程** → [用 Unity 打开](#用-unity-打开)　|　**想拿它做自己的游戏** → [共创说明](共创说明.md)　|　[English quick start](#english-quick-start)

---

## 直接玩

不用装 Unity，也不用注册账号。需要 Windows 10 或 11 的 64 位电脑（目前只在 Windows 11 上试过），下载约 95 MB，解压后约 280 MB。

1. 打开 [发布页](https://github.com/yaoyu190503/ZhuaXiaLiuPai/releases/latest)，在 **Assets** 下面点 **ZhuaXiaLiuPai-v0.1-windows.zip**。旁边的 Source code 是工程文件，不能直接玩。
2. 下载完，在压缩包上点右键 → **全部解压缩**。一定要先解压，不能直接在压缩包里打开。
3. 打开解压出来的文件夹，双击 **ZhuaXiaLiuPai.exe**。
4. 起个名字，选一只动物，主菜单点 **开一局** → **和电脑玩**。

> **Windows 说“已保护你的电脑”**：因为游戏还没有买签名。确认是从上面的发布页下载的，再点“更多信息” → “仍要运行”。
> 有些电脑开着“智能应用控制”，会直接拦下，不给“仍要运行”，这样的电脑暂时玩不了。

不想玩了，把整个文件夹删掉就行，没有安装程序。名字和设置另外存在 `%USERPROFILE%\AppData\LocalLow\ZhuaXiaLiuPai`，想清干净可以一起删。

---

## 用 Unity 打开

想看工程、自己改，才需要这一段。要准备：

- 一台 Windows 10 或 11 的电脑（Mac 和 Linux 没有试过）
- 大约 15 GB 空硬盘，大部分是 Unity 自己占的
- 一个免费的 Unity 账号，装 Unity 时会让你登录

### 第一步：下载工程

**不会用 Git，就用这个办法：**

1. 点这个页面右上方绿色的 **Code** 按钮。
2. 点最下面的 **Download ZIP**。
3. 下载完，在压缩包上点右键 → **全部解压缩**。放在路径短一点的地方，比如 `D:\ZhuaXiaLiuPai`。

一定要先解压，不能直接在压缩包里打开。

**会用 Git：**

```
git clone https://github.com/yaoyu190503/ZhuaXiaLiuPai.git
```

### 第二步：装 Unity

1. 到 [Unity 官网](https://unity.com/download) 下载 **Unity Hub**，装好并登录。它会让你领一个许可证，选免费的 **Personal**。
2. 要装的版本是 **6000.3.31f1**。可以跳过这一条直接做第三步，Hub 发现你没有这个版本时会提示你装；也可以自己到 [版本列表](https://unity.com/releases/editor/archive) 里找。
3. 选组件的时候，什么都不用多勾。

请用同一个版本。版本不同，Unity 会要求转换工程，可能出错。

### 第三步：打开工程

1. 打开 Unity Hub，点 **Projects（项目）** → **Add（添加）** → **Add project from disk（从磁盘添加项目）**。
2. 选刚才解压出来的文件夹。选对的话，里面能直接看到 `Assets`、`Packages`、`ProjectSettings` 三个文件夹。
3. 点列表里的这个工程。**第一次打开要等几分钟**，Unity 在整理素材，不是卡死了。以后就快了。

### 第四步：开始玩

1. 在 Unity 下方的 **Project** 窗口里，打开 `Assets` → `Scenes`，**双击 `Boot`**。
2. 点窗口正上方的 **▶** 按钮。
3. 起个名字，选一只动物。主菜单点 **进大堂**，到处走走；想马上打牌就点 **开一局** → **和电脑玩**。

再点一次 ▶ 就停下。

> 点了 ▶ 什么都没有？多半是没有先双击 `Boot`。

### 自己打一个 exe

1. 菜单 **File** → **Build Profiles**，左边选 **Windows**。
2. 点 **Build**，选一个空文件夹。
3. 等它做完，双击文件夹里的 `.exe`。

要发给朋友，就把**整个文件夹**压缩了发过去，只发 `.exe` 打不开。

---

## 怎么玩

**目标**：第一个把手里的牌弄没。可以打出去，也可以偷偷藏掉。

1. **抽身份**：1 张警长，其余是平民。警长先出。
2. **轮流出牌**：数字要和桌上那张挨着，1 和 5 也算挨着。没有能接的，就摸 1 张。
3. **藏牌**：点一张牌，按住 `S` 或 `D`。1.5 秒牌脱手，再过半秒掉到桌下就藏好了。在这之前都会被抓。最后一张不能藏。
4. **抓人**：警长看到有人藏牌，按 `F` 吹哨，再指那个人。指对了，警徽换给他；指错了，警长罚摸 1 张。警长自己不能藏牌。

牌桌上的按键：

| 按键 | 做什么 |
|---|---|
| 移动鼠标 | 转头看人，别人也看得到你在看谁 |
| 左键点牌 | 选牌 |
| 把牌往上拖 | 出牌 |
| `W` / `A` | 抽烟 / 摸下巴，空手做样子 |
| `S` / `D` | 抽烟藏牌 / 摸下巴藏牌 |
| `E` | 摸 1 张牌 |
| `空格` | 响铃时抢拍，最慢的多摸 1 张 |
| `F` | 警长吹哨 |
| 右键点人 | 揍他一拳，只是好玩 |
| `M` | 开关麦克风，语音默认是关的 |
| `Esc` | 菜单 |

在大堂里走动时，按键是这些（下一版才有）：

| 按键 | 做什么 |
|---|---|
| `W` `A` `S` `D` | 走路，按住 `Shift` 跑 |
| 移动鼠标 | 看四周 |
| `空格` | 跳一下；跟前有沙发、椅子就坐下，再按一次站起来 |
| `Q` | 按住抽烟，松开就收；走着、坐着、在二十一点和桌游桌边都一样 |
| 右键 | 揍人：走路时走近看着谁就揍谁，坐在牌桌边时鼠标指着谁就揍谁。只是好玩 |
| `E` | 用面前的东西：叫局、照镜子、问前台、出门 |
| `G` | 随时挑个游戏，叫大家坐下 |
| `Tab` | 看房间码和客人，再按一次收起来 |
| `X` | 有人叫坐下时，喊“等一下” |

走到二十一点桌边，对着吧凳按 `空格` 就能上桌。按钮都在画面底下，每个按钮上写着它的键。规则在主菜单的 **玩法介绍** → **二十一点**。

**筹码**（下一版才有）：每人进门领 10,000，两种牌用同一份。爪下留牌打完，别人手里每剩一张牌，付给赢家 100。二十一点输光了，酒店借 2,000，一晚只借一次，再不够就按 `Tab` 请朋友送。去筹码柜台还能算题：十以内的加减法，答对一题赚 1 个。

![打完按剩下的牌付筹码，左上角是积分板](docs/chips.jpg)

《爪下留牌》一共 90 张牌，除了常规牌还有响铃、加单、抽牌、贴牌、私账五种特殊牌。每种有什么用，主菜单的 **玩法介绍** 里有图有字。

![六件正装，十只动物](docs/clothes.jpg)

## 和朋友一起玩

一个人当房主，把 6 位房间码发给朋友，朋友点 **输入房间码** 加入。

- 现在发布的 v0.1：房主点 **开一局** → **和朋友玩**，人到齐了朋友点 **准备**，房主点 **开局**。
- 工程里的新版：房主点 **进大堂**，按 `Tab` 看房间码。人到了以后，谁都可以挑个游戏叫大家坐下，不用等房主。

每个人要用同一个版本的游戏，都到 [发布页](https://github.com/yaoyu190503/ZhuaXiaLiuPai/releases/latest) 下载最新的就行。

- 在同一个 Wi-Fi：直接就能连。
- 各在各家：游戏没有自己的服务器，要先用一个虚拟局域网软件把几台电脑连起来。

详细步骤和连不上怎么办，看 [怎么一起玩](文档/怎么一起玩.txt)（写的是新版；v0.1 看压缩包里自带的那份）。

## 常见问题

**Hub 说找不到对应的 Unity 版本**　点提示里的安装，或者按第二步装 6000.3.31f1。

**打开时说有编译错误，问要不要进安全模式**　先看版本是不是 6000.3.31f1。版本对的话，关掉 Unity，删掉工程里的 `Library` 文件夹再打开。这个文件夹是自动生成的，删了会重新做。

**双击以后没反应，或者说缺文件**　多半是没有先解压，或者只拿出了 `.exe`。整个文件夹要放在一起。

**连不上朋友**　看 [怎么一起玩](文档/怎么一起玩.txt) 的第四节。

**还是不行**　在 [Issues](https://github.com/yaoyu190503/ZhuaXiaLiuPai/issues) 里留言，写上你是直接玩还是用 Unity 打开的，再附一张截图。

## 文件夹里有什么

| 位置 | 内容 |
|---|---|
| `Assets/Scenes` | 场景，从 `Boot` 开始 |
| `Assets/Paws/Core` | 规则：出牌、抓人、二十一点、联机消息、三种语言 |
| `Assets/Paws/World` | 酒店大堂、四个场景、桌子、灯光 |
| `Assets/Paws/Characters` | 动物、毛发、衣服 |
| `Assets/Paws/Hands` | 双手动作和牌 |
| `Assets/Paws/Flow` | 菜单和各个页面 |
| `Assets/Paws/App` | 把上面这些接起来，还有联机、语音、音乐 |
| `Assets/Paws/Games` | 接进大堂的小游戏，一个文件夹一个。现在有德州扑克、乌龙（文件夹叫 `Lastbell`），和一个给人照着写的样品 |
| `Assets/Paws/Party` | 写小游戏用的现成牌桌：手牌、筹码、按钮。用法看 [怎么加一个小游戏](文档/怎么加一个小游戏.md) |
| `Assets/Paws/Tests` | 自动测试，在 Unity 的 Test Runner 窗口里运行 |
| `tools` | 开发时用的小脚本，只想玩的话用不到 |

动物、桌子和房间都是用代码生成的，所以找不到模型文件。

## 版权

- 游戏的代码、牌面、动物、场景和音乐：版权归作者所有。
- **可以下载、修改、做成你自己的免费游戏，写明来自《爪下留牌》就行。想拿去赚钱，先在 Issues 里谈。** 具体能做什么、怎么署名、想加新游戏从哪里开始，看 [共创说明](共创说明.md)。
- 这不是通常说的“开源许可证”，因为不能拿去商用。
- 字体 Noto Sans SC 按 SIL Open Font License 使用，见 [许可文件](Assets/Paws/Shared/Resources/Paws/NotoSansSC-LICENSE.txt)。

---

## English quick start

*Sleight of Paw* is an animal card game for 4 to 6 players. Play your cards, or hide them under the table while the sheriff isn't looking. The game is in Chinese, English and German. Windows only.

New in the project, coming in the next release: a hotel lobby you walk around in first person with your friends, with a blackjack table run by an elephant. Everyone starts the night with 10,000 chips, shared by both games: when a round of Sleight of Paw ends, everyone else pays the winner 100 for each card they still hold. Chips are just points in the game and are never worth real money.

**Just play**

1. Open the [latest release](https://github.com/yaoyu190503/ZhuaXiaLiuPai/releases/latest) and download **ZhuaXiaLiuPai-v0.1-windows.zip** (not "Source code").
2. Extract the whole zip, then double-click **ZhuaXiaLiuPai.exe**.
3. If Windows shows "Windows protected your PC", that is because the game is not code-signed. Choose **More info** → **Run anyway** only if you got it from the release page above.
4. Switch the language at the top right of the title screen.

To play with friends on the same Wi-Fi, one player hosts and shares the 6-character room code. Friends elsewhere need a virtual LAN tool first, because the game has no server of its own.

**Open the project in Unity**

1. **Download**: click the green **Code** button → **Download ZIP**, then extract it. Or run `git clone https://github.com/yaoyu190503/ZhuaXiaLiuPai.git`.
2. **Install Unity**: get [Unity Hub](https://unity.com/download) and Unity **6000.3.31f1**. The free Personal license is enough.
3. **Open**: in Unity Hub choose **Add project from disk** and pick the extracted folder, the one that contains `Assets`. The first import takes a few minutes.
4. **Play**: in the Project window double-click `Assets/Scenes/Boot`, then press **▶**.

**Make your own game from it:** you may change it and share your own free version as long as you credit *Sleight of Paw*. Anything that earns money needs permission first. See [the terms](共创说明.md#english). This is not an open-source license.
