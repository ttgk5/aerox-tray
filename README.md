# Aerox Tray

SteelSeries Aerox 3 Wireless 用の軽量な Windows 常駐ツールです。2.4 GHz USB レシーバー（1038:1838、または Dragon Lore 版 1038:1878）で動作します。Bluetooth と USB 有線接続には対応していません。

## 起動

[ビルド済みの AeroxTray.exe](dist/AeroxTray.exe) をダウンロードして起動します。Windows の .NET Framework 4.x が必要です。タスクトレイのアイコンから画面を開いたり終了したりできます。Windows の通知領域に隠れている場合は「^」から表示してください。Windows 起動時の自動起動は画面から選べます。管理者権限や SteelSeries GG は不要です。

## 使い方

- 電池は約 5% 刻みです。マウスがスリープ・圏外・電源オフのときは取得できません。動かしてから再度お試しください。
- DPI は 100〜18000、100 刻みです。適用すると既存の DPI プリセット全体が指定した 1 段階に置き換わります。
- ボタン設定は全ボタンをまとめてマウス本体に書き込みます。今の設定を読み戻す手段がないため、表示される初期値は現在の設定ではありません。適用する前にすべて確認してください。
- ライティングは ON でレインボー、OFF で消灯します。現在の状態は読み取れず、以前の色・明るさ・スマート照明・減光タイマーの設定は置き換わります。起動時の発光モードも変更しますが、明るさなど一部の設定はスリープ後にリセットされる場合があります。
- DPI とボタン設定は適用時に本体に保存されるため、アプリを閉じても維持されます。書き込みに失敗したときはスリープから起こして再試行してください。
- SteelSeries GG の Engine が同時に動作していると、設定の通信が競合する場合があります。応答を確認できないときは GG を終了し、マウスを動かしてから再試行してください。応答がない場合でも、設定が反映・保存されていることがあります。

## ビルド

Windows の .NET Framework 4.x 付属 C# コンパイラを使用します。PowerShell で `./build.ps1` を実行すると `build/AeroxTray.exe` を生成します。配布用ファイルを更新するには `./build.ps1 -OutputPath dist/AeroxTray.exe` を実行してください。追加のパッケージは不要です。

## 技術情報

通信方式は [alloyctl の Aerox 3 Wireless 解析](https://alloy.szymon-wilczek.me/protocol/steelseries-aerox3-wireless.html) と [rivalcfg](https://github.com/flozz/rivalcfg) を参照しています。DPI コード表は rivalcfg（WTFPL）の TrueMove Air 表を使用しています。本ツールは SteelSeries の公式製品ではありません。
