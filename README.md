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

- **75 分**，滅建國飛到場地上方停留約 12 秒，分 2–3 輪變換平台。每輪先標記再施法，命中時定格約 0.32 秒，兩輪之間可以正常操作。普通或特殊平台可變成彈跳、擴大或崩塌平台，玩家腳下的平台保留原本功能。合適的漂移平台不足時，接力平台只改外觀。首輪解鎖後續特殊平台，最後一輪結束後飛碟大笑離開。
- **300 分**，飛碟再度出場，彈響指來召喚牛來。牛來會往能縮短距離的平台追跳，跳完會碰到實際的平台才站住。落空時會繼續下墜。靠近時直接準備撲擊。紫色標記會先預判玩家移動，轉紅後位置鎖定，此時可以移開躲避。牛來每局會攻擊 2–5 次，之後跳錯方向落入虛空，播放翻滾與煙塵退場動畫。光束機器人此時仍未啟動。
- **牛來退場後**，小黃龍先播約一秒的六格捧腹大笑，遊戲和計時短暫停住。笑完後滅建國回來敲兩下飛行器儀表板，接著再次彈響指。光束機器人從這時啟動，保留原本的蓄力警示與攻擊判定。
- **700 分**，Doro 乘粉彩懸浮平台進場。每次先鎖定路線並預警約一秒，再沿直線衝刺，可橫向或斜向。衝刺 2–5 次後，平台會移到所有一般平台下方，裂開爆炸，Doro 直墜虛空。前一段演出若仍在播放，Doro 會等它播完。牛來或 Doro 進場時會中止場上的雷射機器人，待小 Boss 完成退場後才恢復生成。
- 牛來與 Doro 每多 **400 分**輪流登場，前四次是 **300／700／1100／1500 分**。每次完成退場可得 **200 分**，獎分算入下一個門檻。若提前跨過門檻，下一隻會等上一隻與演出結束後才出現。
- 在 `GameTuning.cs` 可調整 `BossSpellScore`、`BossSummonScore`、`MiniBossInterval`、`MiniBossDefeatPoints`、`MinPursuitAttacks`、`MaxPursuitAttacks` 及 `PlayerLaughSeconds`。

## 操作

| 按鍵 | 動作 |
| --- | --- |
| A / D 或 ← / → | 左右移動 |
| Space / W / ↑ | 跳躍 |
| S / ↓ | 穿過腳下的平台，或在空中加速下墜 |
| E | 撿起附近的木箱 |
| 場地內滑鼠左鍵 | 移動游標查看拋物線與紅色預估落點，點左鍵投擲。可用 E 撿回落地的箱子 |
| Esc 或 HUD 暫停鍵 | 暫停。Esc 也能繼續 |
| Enter | 開始、重新開始或繼續 |
| F3 | 切換碰撞框、平台類型與速度、物件數和節奏 |

時間只用於生存紀錄和難度。第一次踩到接力或普通平台得 5 分，第一次踩到安全的特殊平台得 10 分，尖刺不給分。踩破假平台或用木箱擊破都額外得 10 分。從發射到結束都避開同一發雷射得 10 分，用木箱打斷雷射機器人得 20 分。被取消的雷射不計閃避分。踩過的平台會變暗，快消失時仍會亮橘色閃爍。假平台以紫色虛線和 × 標示。新計分的最高分會另存，音效狀態仍保存在本機。

## 調整遊戲與專案結構

| 檔案 | 內容 |
| --- | --- |
| `Assets/Scripts/GameTuning.cs` | 初始血量、重力、跑速、跳躍、操作寬容、生成節奏、難度曲線、光束和木箱參數 |
| `Assets/Scripts/Platforms.cs` | 平台行為、相鄰接力平台的位置限制、各種特殊平台機率 |
| `Assets/Scripts/PlayerPhysics.cs` | 玩家動作、單向平台碰撞、投擲掃掠判定 |
| `Assets/Scripts/Hazards.cs` | 光束怪物、環境事件、木箱和投擲物 |
| `Assets/Scripts/DoroDash.cs` | Doro 的懸浮平台、衝刺預警、爆炸和退場 |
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

使用此版本 Unity 的組件成功編譯遊戲與編輯器指令，並通過二十二組玩法檢查。涵蓋首段接力、單向碰撞、移動平台載送、跳躍緩衝、離地寬容、各種平台、傷害、兩種死亡、重啟、光束警示、木箱及四組各 10 分鐘的生成壓力測試，以及首領分數門檻、多輪施法與短暫定格、平台解鎖、2–5 次攻擊後的退場，遠距離追擊、攻擊落點鎖定、兩次響指與敲擊的順序，笑聲三拍波形，小黃龍大笑、Doro 衝刺，以及小 Boss 輪替與獎分。

目前環境啟動 Unity Editor 時，資產資料庫無法初始化共享記憶體，桌面操作也未獲核准。因此尚未實際驗證 Play 模式的畫面、鍵盤滑鼠和音效，亦尚未輸出 macOS 應用程式。

角色使用你提供的奶龍精靈表。背景、怪物和平台由程式繪製，目前即可直接使用。
