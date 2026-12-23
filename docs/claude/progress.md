# 作業の引き継ぎ

## 現在の状況

- 計画書 `docs/claude/plans/2026-12-23-project-structure.md` を、この会話でまとめて実行する方法で進めている。
- Task 1（Coreの.NET側）とTask 2（Unityからの参照）は完了。`dotnet test` もUnityのEditModeのテストも成功した。

## ブランチ・PR

- ブランチ: `feature/project-structure`（`main` から作成）
- GitHubのリモートはない。PRもない。リポジトリは、計画書のタスク3で公開範囲を確認してから作る。

## 次にやること

1. 計画書のTask 3（CI、全体のレビュー、GitHubのリポジトリ、PR）を進める。

## 決めたことと理由

- 参照方法は「ソースを共有」（案A）。Coreのソースを1か所に置き、Unityと.NETの両方でコンパイルする。DLLのコピーが不要で、導入もURL 1つで済むため。
- 「Unity以外」は、C#（.NET）のプロジェクトを想定する。この前提で案を示し、ユーザーが案Aを選んだ。
- CIで動かすのは `dotnet test` と `.meta` の確認だけ。Unityのテストは、ライセンス情報をGitHubに登録する必要があるので動かさない。
- `UnityProject` は、エディタ付属のURPテンプレートから作り、パッケージをUnity 6000.3の推奨バージョンに上げた。テンプレートのInput System 1.12.0は、6000.3でコンパイルできない。

## 未解決の点

- 3種類の入力のうち、どれから作るか。
- Git URLでの導入は未確認。GitHubにリポジトリを作ったあとで確かめる。

## ハマりやすい点

- Unity Hubでは、必ず `UnityProject` を開く。リポジトリのルートを開くと、ルートに `Assets` や `Library` が作られ、Unity側のテストもコンパイルエラーになる。
- これまでのコミットには、gitに設定された実際のメールアドレスが残っている。公開リポジトリにプッシュする前に、GitHubのnoreplyアドレスに変えるかをユーザーに確認する。
- Unity用パッケージの中に `bin` や `obj` ができると、Unityが読み込んでしまう。csprojはパッケージの外に置く。
