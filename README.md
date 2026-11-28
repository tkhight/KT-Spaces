# KT_Spaces

Windows の仮想デスクトップを、縦横の格子として移動する常駐アプリ。行ごとにマス数を変えられる。

## ダウンロード
Windows 11(x64)用。.NET を同梱しているので、.NET のインストールは不要。

1. [最新の Release](https://github.com/tkhight/KT-Spaces/releases/latest) から、`KT-Spaces-<バージョン>-win-x64.zip` をダウンロードする。
2. zip を**展開する前に**、右クリック →「プロパティ」→「全般」タブの「ブロックの解除」にチェックして「OK」を押す。
3. zip を展開して、`KT_Spaces.exe` を置きたいフォルダに移す。
4. `KT_Spaces.exe` を実行する。

署名していないため、ダウンロードした `exe` を実行すると「Windows によって PC が保護されました」と
表示されることがある。手順 2 の「ブロックの解除」をしておくと、表示されない。
解除するのは、入手元と内容に問題がないと判断した場合だけにする。

解除せずに展開した場合は、次のどちらかで起動する。
- 警告の画面で「詳細情報」→「実行」を押す。
- PowerShell で解除する(パスは置き場所に合わせる)。

  ```powershell
  Unblock-File "C:\Tools\KT_Spaces\KT_Spaces.exe"
  ```

更新するときは、トレイメニューから終了して `KT_Spaces.exe` を置き換える。設定は残る。

## 起動
`KT_Spaces.exe` を実行すると、タスクトレイに常駐する(ソースからビルドした場合は `publish\KT_Spaces.exe`)。
タスクトレイのアイコンには、今のマスの番号を表示する。
自動起動は、トレイメニューの「Windows 起動時に開始」で切り替える。
`exe` を別の場所へ移した場合は、もう一度設定する。

## キー(既定)
| キー | 動作 |
|---|---|
| Ctrl+Alt+Win+矢印 | 上下左右へ移動 |
| Ctrl+Alt+Win+Shift+矢印 | 今のウィンドウを連れて移動 |
| Ctrl+Alt+Win+N | 今の行の右端にマスを追加 |
| Ctrl+Alt+Win+M | 今の行の下に新しい行を追加 |
| Ctrl+Alt+Win+W | 今のマスを削除(ウィンドウは隣へ移る) |
| Ctrl+Alt+Win+F2 | 今のマスを選んだ状態で、編集画面を開く |

- 地図には、左上から行ごとに数えた番号を表示する。名前を付けたマスは名前を表示する。
- 名前はタスクビューのデスクトップ名と同じもの。どちらで変えても反映される。
- 色はマスごとに設定できる。地図の現在地は白い枠と短い線で示し、他のマスは薄くする。
- 上下に移動して真上・真下が無いときは、その行の右端へ移る。
- 「端でループする」を有効にすると、行の端では同じ行の反対の端へ、一番上や下の行では反対の端の行へ移る。
- タスクビューで追加したデスクトップは、最後の行の右端に入る。

## 編集画面
トレイアイコンのダブルクリック、トレイメニューの「格子を編集」、または Ctrl+Alt+Win+F2 で開く。
操作はすぐに実際のデスクトップへ反映する。

- 行の右端の「＋」でマスを追加し、「＋ 行を追加」で一番下に行を追加する。追加しても移動はしない。
- マスを選ぶと、名前と色の変更、そのマスへの移動、削除ができる。名前は Enter か、他の場所を操作したときに反映する。
- 「行を削除」は 2 回続けて押すと実行する。間に他の操作をすると、もう一度確認する。
- 削除したマスにあったウィンドウは、残るマスへ移る。
- 下に短い線があるマスが現在地。外側の枠が選択中のマス。
- 配色は、Windows のアプリのライト・ダーク設定に合わせる。
- 「端でループする」で、端から反対側への移動を切り替える(既定はしない)。
- 一番下の欄で、地図の表示時間、フェードアウト時間、表示位置(9 か所)を変えられる。「試す」で地図を表示する。

### 注意: SylphyHorn との併用
SylphyHorn が起動していると、`Ctrl+Alt+Win+←/→` が KT_Spaces に届かない。
SylphyHorn を終了するか、どちらかのキー割り当てを変える。

## 設定
`%APPDATA%\KT_Spaces\`
- `settings.json`: 端でのループ `Loop`(`true` / `false`)、キー割り当て(`""` で無効)と、地図の表示時間 `MapMilliseconds`(0 で非表示)、
  フェードアウト時間 `MapFadeMilliseconds`(0 ですぐに消す)、位置 `MapPosition`
  (`TopLeft` `Top` `TopRight` `Left` `Center` `Right` `BottomLeft` `Bottom` `BottomRight`)。
  変更後はトレイメニューの「設定を再読み込み」。キー名は .NET の `Keys` の名前(例: `OemPeriod`)。
- `layout.json`: 格子の配置(自動保存)。
- `colors.json`: マスの色(自動保存)。名前は Windows 側に保存される。

## 開発
必要なもの: .NET 8 SDK(外部パッケージは使わない)

```powershell
dotnet publish src\KT_Spaces -c Release -o publish
```

```powershell
dotnet run --project tests\KT_Spaces.Tests
```

テストの引数(`dotnet run --project tests\KT_Spaces.Tests -- --probe` の形で指定):
- なし: 単体テスト
- `--probe`: 仮想デスクトップを読むだけ
- `--live`: デスクトップを追加・切り替え・削除する(画面が切り替わる)
- `--render <png>` / `--render-editor <png>`: 地図 / 編集画面の見本を画像に書き出す

## Windows Update で動かなくなった場合
非公開の COM インターフェースを使っている(Windows 11 25H2 build 26200 で確認)。
IID とメソッドの並びは `src\KT_Spaces\VirtualDesktops.cs` にまとめてある。

## ライセンス
[MIT License](LICENSE)
