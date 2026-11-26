# シュムの大冒険（Unity版）

縮む呪いをかけられたシュムが、120cmから0.01mmまで小さくなりながら仲間と旅する3DアクションRPG。
もとにしているのはGoogleドライブの「シュムの大冒険 Unity版 設計書」（2026/11/24）。

## 今入っているもの（設計書「作る順番」の1・2）

| スクリプト | 役割 |
| --- | --- |
| `Core/SizeSystem.cs` | 本当の身長（cm）。割合で縮む（おそい30分／ふつう20分／はやい12分／止める）、村の中は半分、会話中は停止、1cm未満で速くなる、0.01mm未満で消える、宝石+8cm、倒れたら5cm縮む、身長5cm→HP全回復 |
| `Core/WorldScaler.cs` | 世界を戻す方式。体の大きさが0.1を切ったらシュムを中心に世界を10倍、1.2を超えたら10分の1。0段階〜6段階 |
| `Player/PlayerController.cs` | 移動・走る（1.7倍）・ジャンプ。速さ・重力・当たり判定を体の大きさに合わせる |
| `Player/PlayerStats.cs` | HP・MP（毎秒9回復）、バリアで防げる攻撃、倒れたときの処理 |
| `Combat/MagicCaster.cs` | 火（MP10・前の敵へ飛ぶ）・水（MP30・まわり）・雷（MP50）。威力は体の大きさの1.5乗 |
| `Combat/Barrier.cs` | バリア（MP20以上で張れる・毎秒MP25） |
| `Camera/CameraRig.cs` | 後ろから追うカメラ。小さいほど低く広く。壁にめりこまない。切り取り距離も合わせる |
| `Player/SyumuAnimator.cs` | FBXのアニメ名（idle、run、jump_up、fall、fall_land、Attack01、Magic_LR、barrier01、Damage01）をそのまま再生 |
| `World/Gem.cs`・`VillageZone.cs`・`TrainingDummy.cs`・`GroundFollower.cs` | 宝石、村の範囲、練習用の的、足元の地面 |
| `Debug/SizeTestBootstrap.cs`・`UI/DebugHud.cs` | 素材なしで遊べる確認用シーンと画面表示 |

## 使い方

1. 今のUnityプロジェクトに `Assets/Syumu` フォルダをそのままコピーする
   （このリポジトリをUnity Hubでそのまま開いてもよい。Unity 2022.3以降）
2. メニュー **Syumu → 大きさテストシーンを作る** を押す
3. 再生する

### 操作

| キー | 動き |
| --- | --- |
| WASD / Shift / Space | 移動 / 走る / ジャンプ |
| J・K・L（Z・X・C） | 火・水・雷 |
| B | バリア |
| 右ドラッグ・矢印キー | カメラ |
| H | 身長5cm → HP全回復 |
| F1 | 縮む速さを切りかえ |
| F3 | 会話中のまね（縮みが止まる） |
| PageDown / PageUp | 身長を半分 / 2倍（デバッグ） |
| F5 | 倒れる |

## 自分のFBXモデルを使う

- テストシーンの `SizeTestBootstrap` の **Syumu Model Prefab** にシュムのプレハブを入れると、仮の図形の代わりに使う
- モデルは足元が原点、高さ1.2ユニット（120cm）、前が +Z になるようにしておく
- Animator Controller の状態名を FBX のアニメ名（idle、run…）と同じにすれば、そのまま再生される

## 自分のシーンに組みこむときの決まり

- 世界のもの（地面、建物、魔物、宝石）は全部 **WorldRoot の子**にする
- シュムとカメラは WorldRoot の子にしない
- 動くもの（弾、魔物）は `WorldScaler.Instance.Rescaled` を受けて速さを `f` 倍する
- 平らな地面の当たり判定は `GroundFollower` を使う（とても小さくなったときのガタつきを防ぐ）

## 次にやること（設計書「作る順番」）

3. セア村（村人、ピアが仲間になる、呪いをかけられる、宝石）
4. セア村のすき間（ミクロ・ナノ、ダニ・クマムシ）
5. ヘクタールの森（すにゃいむ、アクト、すにゃいむきんぐ）
6. ステージセレクトと保存
