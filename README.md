# Pixel Platform Survival

Unity 6.6（6000.6.8f1）的單人像素平台生存遊戲。場地邏輯解析度為 720 × 720，並以等比縮放適應不同視窗。寬視窗在場地右側顯示操作與平台提示。

完整系統與玩法規格見 [運作邏輯與系統分類](docs/GAMEPLAY-ARCHITECTURE.md)。

## 啟動

1. 在 Unity Hub 選擇「Add project from disk」，加入包含 `Assets`、`Packages`、`ProjectSettings` 的 `PixelPlatformSurvival` 資料夾。
2. 用 Unity 6000.6.8f1 開啟專案。若原本是空白場景，專案會自動開啟 `Survival`。選 **Pixel Survival → Play game** 可直接開啟遊戲場景並進入 Play 模式。
3. 在 **Game** 分頁點 **Start Run** 或按 Enter。站上薄荷色的接力平台後，留意平台邊緣開始閃爍的時機。

若要輸出 macOS 應用程式，在編輯器選擇 **Pixel Survival → Build macOS game**。需要對應版本的 Mac Build Support，輸出位於 `Builds/Pixel Platform Survival.app`。

## 平台配置

安全接力平台和漂移平台使用不同的高度。平台的落腳面至少相隔 45 像素，一個高度在原平台離場前會保留。場上最多同時有 7 塊平台，其中最多 4 塊是接力平台。相鄰接力平台的高度差最多 90 像素，可用一次正常跳躍抵達。

## 滅建國與牛來

- **200 分**，滅建國飛碟入場，定格玩法與計時約 4 秒，飛碟的入場、施法與大笑都會完整播完。張嘴的第一格會觸發三拍低沉合成笑聲。揮手後紫色能量沿標記飛向場內的普通平台，讓目標變成彈跳、擴大或崩塌平台。玩家腳下和安全接力路線會保留，從此開始生成其他特殊平台。
- **400 分**，飛碟再度出場，彈響指來召喚牛來。牛來會往能縮短距離的平台追跳，跳完會碰到實際的平台才站住。落空時會繼續下墜。靠近時直接準備撲擊。紫色標記會先預判玩家移動，轉紅後位置鎖定，此時可以移開躲避。牛來每局會攻擊 2–5 次，之後跳錯方向落入虛空，播放翻滾與煙塵退場動畫。光束機器人此時仍未啟動。
- **牛來退場後**，小黃龍先播約一秒的六格捧腹大笑，遊戲和計時短暫停住。笑完後滅建國回來敲兩下飛行器儀表板，接著再次彈響指。光束機器人從這時啟動，保留原本的蓄力警示與攻擊判定。
- **600 分**，Doro 進場追跳並用同樣的落點預警撲擊。攻擊 2–5 次後會踩空，播放翻倒與煙塵退場動畫。前一段演出若仍在播放，Doro 會等它播完。Doro 在場期間會延後新的雷射機器人，當前機器人可以完成它的攻擊。
- 在 `GameTuning.cs` 可調整 `BossSpellScore`、`BossSummonScore`、`DoroScore`、`MinPursuitAttacks`、`MaxPursuitAttacks` 及 `PlayerLaughSeconds`。

## 新角色動畫：棕髮企鵝

在 Unity 選 **Pixel Survival → Preview penguin animation**，不必進入 Play 模式即可預覽。支援播放、暫停、重新播放、1–30 FPS、逐格檢查、循環與左右翻轉；預設為 12 FPS，16 格共約 1.33 秒。綠色水平線為腳底基準線。

素材使用提供文字檔同一輸出資料夾的 `sprite_16_frames_natural_hair_sheet.png`，原樣匯入為 `Assets/Resources/PenguinAtlas.png`。實際圖集為 **1152 × 1760、4 欄 × 4 列、每格 288 × 440**，依先左後右、先上後下播放。文字檔提到的 1072 × 1720 是生成參考規格，播放採用實際素材尺寸。保留完整頭髮、雙鰭、橘色提示和吐氣效果，使用透明、無壓縮、Point filtering、無 mipmaps 的匯入設定。

動畫順序為微笑待機 → 蓄力抬鰭 → 閉眼大喊（第 9 格最強）→ 收勢 → 吐氣 → 回到微笑。原始動畫說明保存在 `Assets/AnimationSources/PenguinGenerationPrompt.txt`。

首次匯入會建立 `Assets/Prefabs/Penguin.prefab`，也能從 **Pixel Survival → Create penguin animation prefab** 建立或選取。Prefab 的 `PenguinAnimation` 使用 SpriteRenderer 播放整格動畫，支援循環及單次播放，提供 `Play()`、`Pause()`、`Resume()`、`SetFrame()`；世界座標原點位於腳底。`FrameUV()` 可供現有 IMGUI 場地繪製系統共用。現有遊戲相機的 cullingMask 為 0，因此直接拖進 Survival 場景不會顯示 SpriteRenderer；目前請使用專用預覽視窗檢查，接入玩法時再由場地繪製系統顯示。

角色動畫已建立；以下射擊模型獨立準備，尚未接入實際遊戲。

### 企鵝射擊機制準備（尚未接入遊戲）

`Assets/Settings/PenguinShooter.asset` 是獨立設定資產，可在 Inspector 調整。預設隨機選擇上、下、左、右其中一側，沿該側的中央、向場內內縮 28 像素出現；關閉 Random Edge 後可指定 Edge，Edge Position 控制沿邊位置（0–1）。未設定自動生成時間、分數門檻或出現頻率。

出現後等待 **1 秒**，在發射瞬間記錄玩家中心位置，向該位置發射 **1 顆直線子彈**；玩家移動後子彈不轉向、不追蹤。預設彈速 260 像素／秒、半徑 6 像素、傷害 1、存活 4 秒；發射後 0.65 秒敵人進入退場狀態，已發射子彈繼續飛行。以上數值均可調整。

`PenguinShooter` 為獨立模擬類別：建立時傳入設定、可遊玩的場地矩形及隨機來源；每步呼叫 `Tick(dt, playerCenter)`。採用現有場地座標（右為 +X、下為 +Y），一秒延遲從模型建立起算。暫停時停止 Tick 即會一起暫停。設定在建立時複製，修改資產不影響已存在的敵人。提供 Waiting → Fired → Retired 狀態、WarningProgress、鎖定目標與子彈資料供後續呈現。

`PenguinBullet` 提供當前／前一步位置、速度、半徑、傷害及 Active。未接入碰撞或傷害；後續應使用前後位置做掃掠判定，命中後呼叫 `Consume()`，再沿用玩家既有受傷無敵規則。Retired 只表示敵人退場，呼叫端仍需更新尚未消失的子彈。角色動畫、發射特效、音效、場外回收及生成排程均待正式整合。

選 **Pixel Survival → Check penguin shooter preparation** 可執行獨立機制檢查。此機制沒有掛入 `RunWorld`、`GameManager`、`ArenaView`、場景或角色 Prefab，因此目前遊戲不會生成此敵人或子彈。

## 操作

| 按鍵 | 動作 |
| --- | --- |
| A / D 或 ← / → | 左右移動 |
| Space / W / ↑ | 跳躍 |
| E | 撿起附近的木箱 |
| 場地內滑鼠左鍵 | 朝游標所在一側投擲木箱，箱子落地後可用 E 撿回 |
| Esc 或 HUD 暫停鍵 | 暫停。Esc 也能繼續 |
| Enter | 開始、重新開始或繼續 |
| F3 | 切換碰撞框、平台類型與速度、物件數和節奏 |

生存每秒得 12 分。落到與上次計分不同的平台得 10 分，木箱揭穿假平台得 40 分、打斷光束怪物得 180 分。主選單與暫停選單可調整音效，音效狀態與最高分會保存在本機。

## 調整遊戲與專案結構

| 檔案 | 內容 |
| --- | --- |
| `Assets/Scripts/GameTuning.cs` | 初始血量、重力、跑速、跳躍、操作寬容、生成節奏、難度曲線、光束和木箱參數 |
| `Assets/Scripts/Platforms.cs` | 平台行為、相鄰接力平台的位置限制、各種特殊平台機率 |
| `Assets/Scripts/PlayerPhysics.cs` | 玩家動作、單向平台碰撞、投擲掃掠判定 |
| `Assets/Scripts/Hazards.cs` | 光束怪物、環境事件、木箱和投擲物 |
| `Assets/Scripts/BossEncounter.cs`、`BossView.cs` | 首領分數門檻、飛碟演出、平台施法、牛來追擊和雙角色像素特效 |
| `Assets/Scripts/RunWorld.cs`、`GameManager.cs` | 固定 120 Hz 模擬、計分、傷害與回饋、場景輸入及狀態切換 |
| `Assets/Scripts/ArenaView.cs`、`PixelDraw.cs`、`InterfaceView.cs` | 場地像素繪製、角色動畫、HUD 與選單 |
| `Assets/Scripts/ChiptuneAudio.cs` | 即時合成的街機音效及音量開關 |
| `Assets/Resources/DragonAtlas.png` | 由提供的奶龍精靈表切出的 6 欄 × 5 列動畫圖集 |
| `Assets/Resources/BossAtlas.png`、`CowAtlas.png` | 你提供的飛碟 30 格與牛來 30 格動畫圖集 |
| `Assets/Resources/DragonLaughAtlas.png`、`DoroAtlas.png` | 你提供的小黃龍 6 格大笑與 Doro 24 格動畫 |
| `Assets/Editor/GameplayChecks.cs` | 可從 **Pixel Survival → Run gameplay checks** 執行的玩法檢查 |

降低 `JumpSpeed` 或增加 `Gravity` 會壓縮安全跳躍距離。調整後可重跑玩法檢查，並在 Play 模式試跳接力平台。提高 `ProgressSeconds` 可放慢難度爬升，調高 `BossBeamDelay` 可延後第二次響指到首隻雷射機器人出場的間隔。

## 驗證狀態

使用此版本 Unity 的組件成功編譯遊戲與編輯器指令，並通過十七組玩法檢查。涵蓋首段接力、單向碰撞、移動平台載送、跳躍緩衝、離地寬容、各種平台、傷害、兩種死亡、重啟、光束警示、木箱及四組各 10 分鐘的生成壓力測試，以及兩次首領門檻、定格、平台解鎖、2–5 次攻擊後的退場，遠距離追擊、攻擊落點鎖定、兩次響指與敲擊的順序，笑聲三拍波形，以及小黃龍大笑和 600 分 Doro 的完整流程。

目前環境啟動 Unity Editor 時，資產資料庫無法初始化共享記憶體，桌面操作也未獲核准。因此尚未實際驗證 Play 模式的畫面、鍵盤滑鼠和音效，亦尚未輸出 macOS 應用程式。

角色使用你提供的奶龍精靈表。背景、怪物和平台由程式繪製，目前即可直接使用。
