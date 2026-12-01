# KT_Spaces

Windows の仮想デスクトップを格子状に移動する常駐アプリ(C# / .NET 8 / WinForms)。使い方は README.md。

## 構成
- 外部パッケージは使わない(テストも自前のコンソールアプリ)。
- 非公開の COM 定義は `src/KT_Spaces/VirtualDesktops.cs` にまとめる。

## 変更した場所 → 実行するテスト
単体: `dotnet run --project tests\KT_Spaces.Tests`(画面は変化しない)
読み取り: 上に `-- --probe` を付ける(画面は変化しない)
実機: 上に `-- --live` を付ける(画面が切り替わる)

| 変更した場所(`src/KT_Spaces/`) | 実行するテスト |
|---|---|
| `GridLayout.cs` / `SpacesController.cs` / `Storage.cs` / `IDesktops.cs` | 単体 |
| `Hotkeys.cs` | 単体 + キー操作の確認 |
| `VirtualDesktops.cs` / `Native.cs` / `HString.cs` | 読み取り + 実機 |
| `TrayApp.cs` / `Program.cs` | ビルド + アプリを起動して該当の操作を確認 |
| `MapOverlay.cs` / `MapRenderer.cs` | 単体 + `-- --render <png>` の画像を確認 + 実際の地図(2 枚のモニター) |
| `GridEditor.cs` / `EditorStyle.cs` / `RowRemovalConfirm.cs` | 単体 + `-- --render-editor <png>` の画像を確認 + アプリで追加・移動・削除を確認 |
| `IconRenderer.cs` | 単体 + `-- --render-icon <png>` の画像を確認 + `-- --make-icon src\KT_Spaces\app.ico` で作り直す + 通知領域の表示を確認 |
| `FlashingTabs.cs` / `TaskbarTabs.cs` | 単体 + テスト用のウィンドウを点滅させて、タスクバーの表示と、**ウィンドウの所属デスクトップが変わらないこと**を実機で確認(`DeleteTab` は所属を外すので、画像だけでは不十分) |
| README などの文書のみ | 不要 |

## テスト時の注意
- 実機テストとキー操作の確認は、実行前に理由を伝える(その間 PC を操作できない)。
- キー操作の確認では、移動先が変わったことを毎回確かめる(「戻る」だけの確認は、動かなくても成功してしまう)。
- ユーザーの既存のデスクトップは削除しない。削除するのは、テストで追加したものだけ。
- SylphyHorn が起動していると `Ctrl+Alt+Win+←/→` が届かない。

## ビルド
発行先の exe が起動中だと失敗するので、先にトレイメニューから終了する。

`dotnet publish src\KT_Spaces -c Release -o publish`
