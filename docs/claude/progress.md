# 作業の引き継ぎ

## 現在の状況

- 計画書 `docs/claude/plans/2026-12-23-project-structure.md` を、この会話でまとめて実行する方法で進めている。
- Task 1（Coreの.NET側）とTask 2（Unityからの参照）は完了。`dotnet test` もUnityのEditModeのテストも成功した。
- Task 3（CI、レビュー、GitHubのリポジトリ）も進め、PRがマージ待ち。

## ブランチ・PR

- ブランチ: `feature/project-structure`（`main` から作成）
- リポジトリ: https://github.com/eyunya11/RoadGenerator （公開）
- PRは `feature/project-structure` から `main` へ1つ。`gh pr status` で確かめる。マージはユーザーが行う。

## 次にやること

1. PRがマージされたら、`main` から新しいブランチを切る。
2. 3種類の入力のうち、最初に作るものを決めて設計する。

## 決めたことと理由

- 参照方法は「ソースを共有」（案A）。Coreのソースを1か所に置き、Unityと.NETの両方でコンパイルする。DLLのコピーが不要で、導入もURL 1つで済むため。
- 「Unity以外」は、C#（.NET）のプロジェクトを想定する。この前提で案を示し、ユーザーが案Aを選んだ。
- CIで動かすのは `dotnet test` と `.meta` の確認だけ。Unityのテストは、ライセンス情報をGitHubに登録する必要があるので動かさない。
- `UnityProject` は、エディタ付属のURPテンプレートから作り、パッケージをUnity 6000.3の推奨バージョンに上げた。テンプレートのInput System 1.12.0は、6000.3でコンパイルできない。
- Git URLでの導入は、一時的なUnityプロジェクトで確認済み。URLは `https://github.com/eyunya11/RoadGenerator.git?path=/Packages/com.eyunya11.roadgenerator`。

## レビューで見送った点

どれも軽いもので、直すかどうかはユーザーが決める。

- `tools/check-meta.sh` は手元のファイルを見るので、空のフォルダや `git add` 忘れはCIで初めて見つかる。
- リポジトリのルートをUnityで開いたときの生成物が、`.gitignore` の対象外。
- `.gitattributes` がなく、改行コードが各自のgit設定に左右される。
- `UnityProject` のアプリ識別子がテンプレートのまま。アプリとしてビルドするときに直す。

## 未解決の点

- 3種類の入力のうち、どれから作るか。
- `UnityProject` をエディタで開いたときの表示とConsoleは未確認。一度ユーザーに開いてもらう。

## ハマりやすい点

- Unity Hubでは、必ず `UnityProject` を開く。リポジトリのルートを開くと、ルートに `Assets` や `Library` が作られ、Unity側のテストもコンパイルエラーになる。
- コミットのメールアドレスには、GitHubのnoreplyアドレスを使う（このリポジトリのgit設定に入れてある）。別の場所にcloneしたときは設定し直す。
- Unity用パッケージの中に `bin` や `obj` ができると、Unityが読み込んでしまう。csprojはパッケージの外に置く。
