# フォルダ構成とCoreの参照方法 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 同じCoreのソースを、`dotnet test` とUnityの両方でコンパイルし、テストできる状態にし、GitHubのCIでも確認する。

**仕組み:** Coreのソースは、Unity用パッケージの `Runtime/Core/` だけに置く。`src/` のcsprojはそのソースを直接コンパイルし、`UnityProject` はパッケージを `file:` で参照する。

**使うもの:** Unity 6000.3.16f1、.NET SDK 10、NUnit、GitHub Actions

**設計書:** [2026-12-23-project-structure-design.md](../specs/2026-12-23-project-structure-design.md)

## 全体の制約

- Coreは .NET Standard 2.1 と C# 9.0。NuGetパッケージに依存させない。
- Coreのasmdefは「No Engine References」を有効にする。
- パッケージ名は `com.eyunya11.roadgenerator`、バージョンは `0.1.0`、対応するUnityは `6000.3` 以降。
- 名前空間とアセンブリ名は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。`RoadGenerator.Unity` と `RoadGenerator.Editor` は使わない。
- `Runtime/Unity/` と `Editor/` は、この計画では作らない。
- git worktreeは使わず、`feature/project-structure` ブランチで作業する。コミットメッセージは日本語。
- コマンドは、リポジトリのルートでGit Bashから実行する。

## 見落としやすい点

どれも、担当するタスクの手順に確認を入れてある。

1. `.meta` のないファイルが混ざる: 導入した側のUnityで無視されるので、1つも残さない（タスク2）。以後はCIでも見つける（タスク3）。
2. Unity向けの無視設定が `src/` と `tests/` のcsprojまで無視する: 両方ともgitで管理できる状態にする（タスク1）。
3. Coreに `UnityEngine` を使うコードが入る: ビルドが失敗する（タスク1）。
4. CoreにC# 10以降の書き方が入る: Unityに持ち込む前に、.NET側のビルドが失敗する（タスク1）。
5. パッケージの中に `bin` や `obj` ができる: 1つも作られない（タスク1）。

---

### Task 1: Coreを.NETでビルド・テストできるようにする

**ファイル:**

- 作成: `.gitignore`、`RoadGenerator.slnx`
- 作成: `src/RoadGenerator.Core/RoadGenerator.Core.csproj`
- 作成: `Packages/com.eyunya11.roadgenerator/Runtime/Core/CoreProbe.cs`
- テスト: `tests/RoadGenerator.Core.Tests/RoadGenerator.Core.Tests.csproj`、`tests/RoadGenerator.Core.Tests/CoreProbeTests.cs`
- 変更: `CLAUDE.md`（実行・確認、スキル）

**タスク2に渡すもの:** `RoadGenerator.Core.CoreProbe`（`public static class`）の `public static string AssemblyName { get; }`

- [x] **手順1: `.gitignore` を書く**

```gitignore
# .NET
/src/**/bin/
/src/**/obj/
/tests/**/bin/
/tests/**/obj/

# Unity
/UnityProject/[Ll]ibrary/
/UnityProject/[Tt]emp/
/UnityProject/[Oo]bj/
/UnityProject/[Bb]uild/
/UnityProject/[Bb]uilds/
/UnityProject/[Ll]ogs/
/UnityProject/[Uu]ser[Ss]ettings/
/UnityProject/[Mm]emoryCaptures/
/UnityProject/*.csproj
/UnityProject/*.sln
/UnityProject/*.slnx

# エディタ
.vs/
.idea/
*.user
```

- [x] **手順2: Coreのcsprojを書く**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../Packages/com.eyunya11.roadgenerator/Runtime/Core/**/*.cs" LinkBase="Core" />
  </ItemGroup>
</Project>
```

- [x] **手順3: テスト用のcsprojとソリューションを作る**

テスト用のcsprojは `net10.0`、`IsPackable` は `false` とし、Coreのcsprojを参照する。入れるパッケージは `Microsoft.NET.Test.Sdk` 17.14.0、`NUnit` 4.3.2、`NUnit3TestAdapter` 5.0.0 の3つだけにする。

```bash
dotnet new sln -n RoadGenerator
dotnet sln add src/RoadGenerator.Core tests/RoadGenerator.Core.Tests
```

- [x] **手順4: 失敗するテストを書く**

UnityのNUnitは古い版なので、両方で動く `Assert.That` の書き方だけを使う。

```csharp
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class CoreProbeTests
    {
        [Test]
        public void AssemblyName_IsCore()
        {
            Assert.That(CoreProbe.AssemblyName, Is.EqualTo("RoadGenerator.Core"));
        }
    }
}
```

- [x] **手順5: 失敗を確かめる**

実行: `dotnet test`
期待: `CoreProbe` が見つからないというコンパイルエラーになる。

- [x] **手順6: `CoreProbe` を書く**

`AssemblyName` は、文字列を直接書かず、`CoreProbe` が入っているアセンブリの名前を返す。クラスのコメントに「接続確認用の仮の型。最初の機能を作るときに消す」と書く。

- [x] **手順7: 成功を確かめる**

実行: `dotnet test`
期待: 成功1、失敗0。

- [x] **手順8: 混ざってはいけないコードで、ビルドが失敗することを確かめる**

`Runtime/Core/Bad.cs` を一時的に作り、次の2つを1つずつ試す。終わったら `Bad.cs` を消す。

| `Bad.cs` の内容 | `dotnet build src/RoadGenerator.Core` で期待するエラー |
|---|---|
| `using UnityEngine;` | CS0246 |
| `namespace RoadGenerator.Core;` | CS8773 |

- [x] **手順9: 生成物とgitの状態を確かめる**

```bash
find Packages -name bin -o -name obj
git check-ignore src/RoadGenerator.Core/RoadGenerator.Core.csproj tests/RoadGenerator.Core.Tests/RoadGenerator.Core.Tests.csproj
git status --short --untracked-files=all
```

期待: 最初の2つは何も表示しない。3つ目に `bin`、`obj`、`Bad.cs` が出ない。

- [x] **手順10: `CLAUDE.md` に、動くことを確かめたコマンドを書く**

「実行・確認」の「ビルドとテストのコマンドはまだない」の行を、次に置き換える。

```markdown
- Coreのビルドとテストは、ルートで `dotnet test` を実行する。
```

「スキル」に次の行を足す。

```markdown
- TDD: Coreのテストは、Claudeが `dotnet test` で失敗と成功を確かめる。Unity側のテストはClaudeが実行できないので、Test Runnerでの実行をユーザーに頼む。
```

- [x] **手順11: コミットする**

```bash
git add .gitignore RoadGenerator.slnx src tests Packages CLAUDE.md
git commit -m "feat: Coreを.NETでビルド・テストできるようにする"
```

---

### Task 2: 同じCoreをUnityから使えるようにする

**ファイル:**

- 作成: `Packages/com.eyunya11.roadgenerator/package.json`、`Packages/com.eyunya11.roadgenerator/LICENSE.md`
- 作成: `Packages/com.eyunya11.roadgenerator/Runtime/Core/RoadGenerator.Core.asmdef`
- テスト: `Packages/com.eyunya11.roadgenerator/Tests/Editor/RoadGenerator.UnityEditorTools.Tests.asmdef`、`Packages/com.eyunya11.roadgenerator/Tests/Editor/CoreReferenceTests.cs`
- 作成（ユーザー）: `UnityProject/`
- 変更: `UnityProject/Packages/manifest.json`、`CLAUDE.md`、`docs/claude/progress.md`

**タスク1から使うもの:** `RoadGenerator.Core.CoreProbe.AssemblyName`

- [x] **手順1: `package.json` と `LICENSE.md` を作る**

```json
{
  "name": "com.eyunya11.roadgenerator",
  "version": "0.1.0",
  "displayName": "Road Generator",
  "description": "道路を生成するツール",
  "unity": "6000.3",
  "license": "MIT",
  "author": { "name": "eyunya11" }
}
```

`LICENSE.md` は `LICENSE` をそのままコピーする。`diff LICENSE Packages/com.eyunya11.roadgenerator/LICENSE.md` が何も表示しなければよい。

- [x] **手順2: Coreのasmdefを書く**

```json
{
  "name": "RoadGenerator.Core",
  "rootNamespace": "RoadGenerator.Core",
  "references": [],
  "autoReferenced": true,
  "noEngineReferences": true
}
```

- [x] **手順3: Unity側のテストを書く**

```json
{
  "name": "RoadGenerator.UnityEditorTools.Tests",
  "rootNamespace": "RoadGenerator.UnityEditorTools.Tests",
  "references": [
    "RoadGenerator.Core",
    "UnityEngine.TestRunner",
    "UnityEditor.TestRunner"
  ],
  "includePlatforms": ["Editor"],
  "overrideReferences": true,
  "precompiledReferences": ["nunit.framework.dll"],
  "autoReferenced": false,
  "defineConstraints": ["UNITY_INCLUDE_TESTS"]
}
```

`CoreReferenceTests`（名前空間 `RoadGenerator.UnityEditorTools.Tests`）に、次のテストを1つ書く。

```csharp
[Test]
public void Core_IsCompiledAsItsOwnAssembly()
{
    Assert.That(CoreProbe.AssemblyName, Is.EqualTo("RoadGenerator.Core"));
}
```

- [x] **手順4（ユーザー）: Unityプロジェクトを作る**

> 実際には、エディタ付属のURPテンプレートからClaudeが作った。Unity Hubでの操作でルートがプロジェクトとして開かれたため、ユーザーの了解を得て変えた。

Unity Hubの「New project」で、次のとおり作ってもらう。

- エディタのバージョン: 6000.3.16f1
- テンプレート: Universal 3D
- プロジェクト名: `UnityProject`
- 場所: リポジトリのルート
- Unity CloudやUnity Version Controlへの接続: 使わない

確認: `UnityProject/ProjectSettings/ProjectVersion.txt` に `6000.3.16f1` と書かれている。

- [x] **手順5: パッケージを参照させる**

`UnityProject/Packages/manifest.json` に次の2つを足す。ほかの行は変えない。

```json
"dependencies": {
  "com.eyunya11.roadgenerator": "file:../../Packages/com.eyunya11.roadgenerator"
},
"testables": ["com.eyunya11.roadgenerator"]
```

- [x] **手順6（ユーザー）: Unityで確かめる**

> 実際には、Claudeが画面なしのモードでテストを実行した。エディタでの表示は、まだ誰も確かめていない。

1. Unityのウィンドウに戻り、読み込みが終わるのを待つ。
2. Consoleに赤いエラーがないことを見る。
3. `Window > General > Test Runner` を開き、EditModeのテストをすべて実行する。

期待: `Core_IsCompiledAsItsOwnAssembly` が成功する。失敗したときは、Consoleかテストの表示を送ってもらい、原因を調べてから直す。

- [x] **手順7: `.meta` とgitの状態を確かめる**

```bash
find Packages/com.eyunya11.roadgenerator -mindepth 1 ! -name '*.meta' | while read -r f; do [ -e "$f.meta" ] || echo "metaなし: $f"; done
git status --short --untracked-files=all | grep -E 'UnityProject/(Library|Temp|Logs|UserSettings|[^/]*\.(csproj|slnx?)$)'
dotnet test
```

期待: 最初の2つは何も表示しない。`dotnet test` は成功1、失敗0。

- [x] **手順8: `CLAUDE.md` と `progress.md` を更新する**

- 「構成」の「（まだ作っていない）」を消し、`Runtime/Unity/` と `Editor/` は最初のコードを書くときに作ることを書く。
- 「作業進捗」の現在を「フォルダ構成とCoreの参照は完了。次はCI」に、次の候補の先頭を「3種類の入力のうち、最初に作るものを決める」にする。
- `progress.md` も同じ状態に合わせる。未解決の点には「Git URLでの導入は、GitHubにリポジトリを作ったあとで確認する」を残す。

- [x] **手順9: コミットする**

```bash
git add Packages UnityProject CLAUDE.md docs/claude
git commit -m "feat: CoreをUnityパッケージとして参照できるようにする"
```

### Task 3: GitHubのCIで確認する

**ファイル:**

- 作成: `tools/check-meta.sh`、`.github/workflows/ci.yml`
- 変更: `CLAUDE.md`、`docs/claude/progress.md`

**前のタスクから使うもの:** ルートで動く `dotnet test`、`.meta` がそろった `Packages/com.eyunya11.roadgenerator`

- [x] **手順1: `tools/check-meta.sh` を書く**

名前が `.` で始まるものと `~` で終わるものは、Unityが読み込まないので調べない。

```bash
#!/usr/bin/env bash
# Unity用パッケージの .meta に、付け忘れや余りがないかを調べる。
set -euo pipefail
cd "$(dirname "$0")/.."

package="Packages/com.eyunya11.roadgenerator"
test -d "$package"

status=0
while IFS= read -r -d '' path; do
  case "$path" in
    *.meta)
      [ -e "${path%.meta}" ] || { echo "元のファイルがない: $path"; status=1; } ;;
    *)
      [ -e "$path.meta" ] || { echo ".metaがない: $path"; status=1; } ;;
  esac
done < <(find "$package" -mindepth 1 \( -name '.*' -o -name '*~' \) -prune -o -print0)
exit "$status"
```

- [x] **手順2: スクリプトが間違いを見つけることを確かめる**

`Runtime/Core/` に次のファイルを1つずつ一時的に作り、`bash tools/check-meta.sh; echo $?` を実行する。終わったら消す。

| 状態 | 期待 |
|---|---|
| 何も足さない | 何も表示せず `0` |
| `Extra.cs` だけがある | `.metaがない` と表示して `1` |
| `Gone.cs.meta` だけがある | `元のファイルがない` と表示して `1` |

- [x] **手順3: `.github/workflows/ci.yml` を書く**

```yaml
name: CI

on:
  pull_request:
  push:
    branches: [main]

permissions:
  contents: read

jobs:
  core:
    name: Coreのテスト
    runs-on: ubuntu-latest
    timeout-minutes: 10
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          dotnet-version: 10.0.x
      - run: dotnet test

  package:
    name: パッケージの.meta
    runs-on: ubuntu-latest
    timeout-minutes: 5
    steps:
      - uses: actions/checkout@v7
      - run: bash tools/check-meta.sh
```

- [x] **手順4: `CLAUDE.md` を更新してコミットする**

「実行・確認」に次の行を足す。`progress.md` の現在の状況も合わせる。

```markdown
- `.meta` の過不足は `bash tools/check-meta.sh` で調べる。GitHubのCIは、PRと `main` の更新で `dotnet test` とこのスクリプトを動かす。Unityのテストは、ライセンス情報の登録が必要なのでCIでは動かさない。
```

```bash
git add tools .github CLAUDE.md docs/claude
git commit -m "ci: Coreのテストと.metaの確認をGitHub Actionsで動かす"
```

- [x] **手順5: 全体をレビューする**

superpowers:requesting-code-review に沿って、`main` からの差分全体をレビューし、見つかった問題を直す。

- [x] **手順6（ユーザーに確認）: GitHubのリポジトリを作る**

作る前に、名前（`eyunya11/RoadGenerator`）、公開範囲、コミットに残るメールアドレスが見えてよいかをユーザーに確認する。了解を得たら、次を実行する。公開範囲を非公開にするときは `--private` にする。

```bash
gh repo create eyunya11/RoadGenerator --public --source . --remote origin
git push -u origin main
git push -u origin feature/project-structure
```

- [ ] **手順7: PRを作り、CIの結果を確かめる**

PRの文章は日本語で書き、`CLAUDE.md` で決めたスキルで整える。

期待: 「Coreのテスト」と「パッケージの.meta」が両方とも成功する。失敗したときは、ログを読んで原因を直し、もう一度プッシュする。

## 完了後

PRのマージはユーザーが行う。マージされたら、GitHubのURLからパッケージを導入できるかを、別のUnityプロジェクトで確かめてもらう。
