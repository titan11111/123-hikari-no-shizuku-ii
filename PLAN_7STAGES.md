# Unity版 7面化の計画（2026-12-05）
方針：HTML(day121)は完成版・正解データ。Unityで7面を作り、HTMLを超える。

## かんたんに作る仕組み
1. 地形は手で作らない：Tools/export_stages.py がHTMLを実行して全面を書き出す → HTML_export/（済。1面はUnityのstage01.txtと完全一致）
2. 面はデータで切り替える：StageDefinition（地形txt・看板・敵・テーマ・曲・ボス）を読む形にする
3. 絵はHTMLの描画をPNGに撮って流用し、超える部分はCodexと pixel-vfx-forge / magic-object-forge
4. 正解合わせ：HTMLを正解にした自動照合（compare_motion / compare_stage と同じやり方）

## 順番（1面ずつ、遊べる状態で区切る）
| 順 | 内容 | 道具・スキル |
|---|---|---|
| 1 | 面の切り替え土台。吸血魔を1面の連戦から2面へ移す | Unity MCP / unity-pipeline |
| 2 | 装備式（武器・魔法・特殊の付け替え、もちもの） | unity: ui-ugui |
| 3 | 2面 礼拝堂（敵4: book candle shade vbat／仕掛け文字 c q u v z） | |
| 4 | 3面 地獄（敵3: bird egg fish／ボス egg、縦） | |
| 5 | 4面 天球（敵3: cherub guard ophan／ボス seraph、縦） | |
| 6 | 5面 薄明（敵3: crawler moth sentinel／ボス guardian） | |
| 7 | 6面 黒き森（敵4: gargoyle inugami totem treant／ボス reaper） | |
| 8 | 7面 教会（敵は流用／ボス cultist） | |
| 9 | 超える仕上げ：面ごとの曲、演出、手応え、採点 | mml-bgm-forge / craft-game-floors / ui-feel-motion |

新しい敵は17種、新しいボスは5体。ここが一番時間がかかる。
