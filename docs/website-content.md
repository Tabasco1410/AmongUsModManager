# サイトの内容を編集する

サイトにはログイン式の管理画面はありません。内容はGitHub上のファイルで管理し、変更を `main` に反映するとGitHub Actionsが検証後、Firebase Hostingへ自動で公開します。GitHubで直接ファイルを編集するか、ローカルで編集してPull Requestを作成してください。編集内容はHostingへ届く前にこのリポジトリへ保存され、変更履歴から過去の内容も確認できます。

## お知らせ

1. `website/public/News/` に記事をMarkdownで追加します。例: `0013.md`
2. `website/public/News.json` の先頭に記事情報を追加します。

```json
{
  "id": "0013",
  "date": "2026-11-30T12:00:00+09:00",
  "title": "お知らせのタイトル",
  "contentFile": "0013.md"
}
```

`id` は既存記事と重複しない番号にしてください。本文と一覧情報はそれぞれ別ファイルです。本文の画像は `website/public/News/` 以下に置くか、Markdownで公開URLを指定します。

## ブログ

`website/public/blog/` に記事HTMLを追加し、`website/public/blog/index.json` に一覧情報を登録します。記事画像は `website/public/blog/images/` に置き、`thumbnail` は指定する場合に `website/public/images/` からのファイル名を設定します。

## そのほかのページと画像

FAQ、アプリ紹介、ダウンロード案内は `website/public/pages/`、トップページは `website/public/index.html`、共通の表示デザインは `website/public/common.css`、メニューなどの共通処理は `website/public/common.js` にあります。FAQの質問と回答は `website/public/data/help-questions.json` で管理し、アプリ内ヘルプも同じファイルを参照します。トップページのギャラリー画像は `website/public/images/` に置き、`index.html` の `GALLERY_ITEMS` に登録します。

## 公開前の確認

`node scripts/validate-website.mjs` を実行すると、必要なファイル、JSON、記事参照、重複したお知らせIDを確認できます。同じ検証はPull Requestとデプロイ時にも自動実行されます。Firebase CLIのGitHub連携が作成したデプロイ用サービスアカウントとGitHubシークレット `FIREBASE_SERVICE_ACCOUNT_AMONGUSMODMANAGER` は、Firebase Hostingへの公開に使われます。
