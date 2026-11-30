# アーキテクチャとファイル配置

## リポジトリ全体

```text
/
├── AmongUsModManager.slnx  # リポジトリ全体を開くソリューション
├── src/
│   └── AmongUsModManager/  # WinUIアプリのプロジェクト、ソース、アセット
├── website/
│   └── public/             # Firebase Hostingへ配信する静的サイト
├── firebase.json           # Hostingの公開ディレクトリとURL設定
├── docs/                   # 開発・設計ドキュメント
└── scripts/                # 開発・配布用スクリプト
```

`AmongUsModManager.slnx` は `src/AmongUsModManager/AmongUsModManager.csproj` を `src/` ソリューションフォルダーにまとめ、`website/`、`scripts/`、`docs/`、ルート設定ファイルもソリューション項目として表示します。アプリのビルド対象とWebサイトなどの編集対象を分けたまま、Visual Studioからリポジトリ内のファイルを参照できます。アプリ本体のコードは `src/AmongUsModManager/` に置き、Webサイトの公開物は `website/public/` に分離します。

画面は機能ごとに `src/AmongUsModManager/Features/<機能名>/` に配置します。XAML画面はXAMLとコードビハインドを同じ機能フォルダーに置き、既存の名前空間と画面クラス名を維持します。ナビゲーションに画面を追加するときは、既存のナビゲーション構成にも登録します。

```text
src/AmongUsModManager/
├── Features/       # 機能単位の画面と、その機能に閉じた処理
├── Helpers/        # 状態を持たない共通ユーティリティ
├── Models/         # 複数機能で共有するデータ型
├── Resources/      # 画像、ローカライズデータなど
└── Services/       # 複数機能で共有する外部連携・アプリケーションサービス
```

機能固有の状態管理や処理が大きくなった場合は、その機能の中に `ViewModels/`、`Models/`、`Services/` を追加します。共有が必要になった型やサービスだけを共通フォルダーに移し、機能間の依存を増やさないようにします。新規のXAML画面を追加・移動する場合は、プロジェクトファイルの `Page` / `None` 項目設定も同じ配置に合わせて更新してください。

`MainWindow` と `App` はアプリ全体の起動・ウィンドウ・ナビゲーションを担当します。個別機能の実装は機能フォルダーに置き、アプリ全体の責務を担うクラスへ機能固有の処理を集約しないことを基本とします。

Webサイトは `website/public/` を唯一の配信元として管理します。`News.json` と `News/` の記事を編集し、`node scripts/validate-website.mjs` で参照先とIDの重複を検証します。編集場所の案内は `docs/website-content.md` を参照してください。`main` への変更はFirebase CLIが生成する `.github/workflows/firebase-hosting-merge.yml` からFirebase Hostingへ自動デプロイされます。認証情報はFirebase CLIが作成してGitHubシークレット `FIREBASE_SERVICE_ACCOUNT_AMONGUSMODMANAGER` に登録します。
