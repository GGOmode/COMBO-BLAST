# COMBO BLAST

円形アリーナを360°回りながら連射して、中央のボスを倒すアクションシューティング風ブロック崩しです。Unity 6 製、Windows 用、1人用。

![COMBO BLAST](docs/screenshot.png)

## 遊ぶ

[Releases](../../releases) から `COMBO.BLAST.zip` をダウンロードして展開し、`COMBO BLAST.exe` を起動します。

## 操作

| 操作 | キー / マウス |
|---|---|
| パドル(自機)を回す | マウス左右 / A・D / ← → |
| 連射 | 左クリック長押し / Space 長押し |
| 必殺技 COMBO BLAST(ゲージ満タン時) | 右クリック / E / 左Shift |
| カメラ切り替え | V |
| ポーズ | P / Esc |
| 難易度選択(タイトル画面) | ← → |
| ランキング表示(タイトル画面) | Tab |

## 特徴

- **5つの世界と5体のボス**: GUARDIAN / TWIN EYE / FORTRESS CORE / BOMBER / OMEGA。5面のボスを倒すとクリアです。
- **ボスの大技**: 落雷、竜巻、魔法陣から放たれるビーム。
- **コンボ**: 続けて当てるほどスコア倍率アップ。
- **必殺技 COMBO BLAST**: ゲージが満タンになると、弾を消して全方位に一斉射撃。
- **ステージ評価 S / A / B**: クリアタイム、被弾、最大コンボで評価。
- **難易度** EASY / NORMAL / HARD と、上位10件の**ハイスコアランキング**。
- BGM・効果音・モデルはすべてオリジナル(BGMと効果音はプログラムで合成)。

## ボス

![5体のボス](docs/bosses.png)

## 開発

- Unity 6000.3.28f1 で `Blockout2026` プロジェクトを開きます。シーンは `Assets/Scenes/SampleScene.unity`。
- ステージ、UI、ボスの見た目はゲーム開始時にスクリプトが生成します(`Assets/GameManeger.cs`, `Assets/Boss.cs` など)。
- リリースビルドとzip作成は、メニュー **Blockout > リリースビルドしてzipを作る** で行えます。

## クレジット

S0R4 STUDIO ([itch.io](https://s0r4141.itch.io/))

## Blender モデル

`Blender/models.blend` は元の Blender ファイルです(魔法陣・ドラゴン・スライム)。ゲームではこの中の魔法陣だけを FBX に書き出して `Assets/Resources/Models/MagicCircle.fbx` として使っています。
