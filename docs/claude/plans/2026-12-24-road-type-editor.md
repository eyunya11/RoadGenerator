# 種類を作る画面 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 断面の図を見ながら、自分の道路の種類を作れるようにする。種類を直すと、引いてある道路も変わる。

**仕組み:** 帯の足し引きや並べ替え、左右の写しなどの計算はCoreに置く。Unity側は、専用の画面（`EditorWindow`）、断面の図、種類のアセットの作成と削除を受け持つ。種類を直すたびに、開いている道路網の道路を新しい形に合わせ、Ctrl+Zの1回で種類も道路も戻るようにする。

**使うもの:** Unity 6000.3.16f1（UI Toolkit、`generateVisualContent`、`AssetDatabase`、`Undo`）、Unity Test Framework、C# 9.0

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の5つ目「種類を作る画面」の前半を扱う。

## 2つに分ける（提案）

5つ目は大きいので、「引く道具」と同じように、計画書とPRを2つに分ける。

| | 入れるもの |
|---|---|
| **前半（この計画）** | 種類のコピー、断面の編集、地面・高架・トンネル、白線、縁石、歩道の高さ、設計速度、種類の削除 |
| **後半（次の計画）** | 場所ごとの変更（縁石なし、歩道なし、線の種類など）を画面の上で決める操作、道路に置く物（街路樹、街灯） |

後半は、道路の上で範囲を動かす操作と、モデルを並べるしくみで、断面の画面とは別の作りになる。前半だけでも、自分の種類で道路を引ける。

**ここで作らないもの:** 後半のもの。高架とトンネルの形（設定だけ用意し、見た目は断面が変わるだけ）。車線を増減する区間。種類の読み書き（ファイルでの受け渡し）。

## 全体の制約

- 名前空間とアセンブリ名は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型、ファイル名は型名と同じ。privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`）。Coreのテストは `tests/RoadGenerator.Core.Tests/`、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- 長さはメートル、座標は倍精度。帯は左から右へ並べ、左右は始点から終点を見た向き。
- 画面の文は日本語。CS2やMODの文章、画像、コードは使わない。
- ブランチは `feature/road-type-editor`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドをGit Bashから実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら、閉じてもらう。勝手に終了させない。** 以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityのテストのあとにできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。
- 付属の種類（`Pkg/Runtime/Unity/Standard/`）は書き換えない。Git URLで導入した側では読み取り専用で、Coreの `StandardRoadTypes` ともずれるため。

## 画面

「道路を引く」の欄の「種類」の下に「種類を作る・直す」ボタンを足す。押すと専用の画面が開く。メニューの `Window/Road Generator/道路の種類` からも開ける。

設定画面（Inspector）でなく専用の画面にするのは、種類のアセットを選ぶと道路網の選択が外れ、引く道具が終わってしまうため。専用の画面なら、並べて置いて、直しながら引ける。（提案）

```text
┌ 道路の種類 ─────────────────────────────────────────┐
│ 都会の大通り（付属） │ 名前 [街の2車線 のコピー]  設計速度 [40 km/h ▼] │
│ 街の2車線（付属）   │ [地面] [高架] [トンネル]                      │
│ …                 │ ┌ 上から見た図（線と、車線の向きの矢印） ┐        │
│ ▶街の2車線 のコピー  │ │ 歩道 │路肩│ ↑ ┆ ↓ │路肩│ 歩道          │        │
│                   │ └ 断面（高さは3倍に強調）              ┘        │
│                   │   2.00  0.50 3.00 3.00 0.50 2.00  全幅 11.00 m │
│                   │ 選んだ帯: 車線                                 │
│                   │  種類 [車線▼] 幅 [3.0] 向き [前▼]               │
│                   │  右の線 [自動▼] 色 [白▼]                       │
│                   │  [←左へ][右へ→] [左に足す][右に足す] [消す]      │
│                   │ 縁石の高さ [0.15] 幅 [0.15] 歩道の高さ [0.05]    │
│                   │ [左を右に写す] [右を左に写す]                    │
│ [コピーして作る][消す]│ 目安: 歩道は2.0 m以上（道路構造令11条）          │
└───────────────────┴─────────────────────────────┘
```

| 操作 | 動き |
|---|---|
| コピーして作る | 選んでいる種類をコピーし、「〇〇 のコピー」という名前で一覧に足す。次に引く種類も、それに変える |
| 図の帯をクリック | その帯を選ぶ。下の欄で直す |
| 数字や選択を変える | すぐに図と、引いてある道路が変わる。数字は、Enterを押すか欄を離れたときに反映する |
| 左に足す、右に足す | 選んだ帯の隣に、同じ種類で同じ幅の帯を足す。種類は、足したあとに変える |
| 左を右に写す、右を左に写す | 中央を境に、片側をもう片側へ鏡のように写す。車線の向きは逆になる |
| 高架、トンネル | 「専用の断面を使う」を入れると、地面の断面を写して始める。切ると地面と同じになる。専用の断面は残す |
| 消す | 開いているシーンで使っている本数を示して確かめる。消した種類の道路は、灰色の道路として残る |

- 付属の種類を選ぶと、図は見えるが欄は灰色になり、「付属の種類は直せません。コピーして作ってください」と出る。
- 直したことは、Ctrl+Zで1つずつ戻せる。コピーと「消す」はCtrl+Zでは戻せない。消したアセットはOSのごみ箱へ入る。（提案）
- 入れられる数字: 帯の幅は0.1〜30 m、縁石と歩道の高さは0〜1 m、縁石の幅は0〜1 m、設計速度は20〜60 km/hの5段階。外れた数字は、近いほうの端に直す。（提案）
- 車線が1本もない種類は形を作れない。最後の車線は消せず、ほかの種類にも変えられない。
- 並びに決まりは設けない。歩道を車道の間に置いても作り、目安の欄で知らせるだけにする。基準から外れた道路を、作らせずに止めないため。
- 種類を直しても、場所ごとの変更（`Road.Ranges`）は残る。
- 合わせるのは、開いているシーンの道路だけ。閉じているシーンの道路も、開けば新しい種類の形になるが、枝道の付け根は、その道路を次に直すまで元の位置に残る。設計速度を変えたときだけ、ずれが見えることがある（下の「枝道の付け根」）。同じ理由で、消すときの本数にも閉じているシーンの分は入らないので、確かめの文にそう書く。

「中央」の決め方: 中央分離帯があれば、それ。なければ、向きが逆の車線の境目。どちらもなく車線が1本なら、その車線。同じ向きの車線だけなら、車線の並び全体を中央とみなし、その外側だけを写す。

### 目安

直すのを止めずに、`road_standards.md` の値と比べて知らせる。（提案）

| 帯 | 知らせる条件 |
|---|---|
| 車線（前か後ろ） | 幅が2.75 m未満 |
| 車線（両方向） | 幅が3.0 m未満 |
| 路肩 | 幅が0.5 m未満 |
| 歩道 | 幅が2.0 m未満 |
| 縁石 | 歩道があり、高さが15 cm未満 |
| 並び | 歩道か側溝が、車線と車線の間にある |

### 種類の置き場所

道路網は「種類の一覧」（`RoadTypeCatalog`）を指している。空か、付属の一覧なら、そのままでは種類を足せない。初めて「コピーして作る」を押したときに、次のようにする。（提案）

1. `Assets/RoadGenerator/RoadTypeCatalog.asset` がなければ作り、今の一覧の種類をすべて入れる。あれば、それを使い、足りない種類だけを足す。
2. 道路網の「道路の種類」を、その一覧に替える。
3. 新しい種類を `Assets/RoadGenerator/Types/` に作り、一覧に足す。

自分で作った一覧を指している道路網では、その一覧に足す。種類の番号（`Id`）は、ほかと重ならないように自動で決め、画面には出さない。

## 左右が違う種類

片側だけに歩道がある種類などを作れるようになるので、これまで見えなかった不具合を先に直す（「形の計算」で見送った点）。

- 同じ種類の2本を1本にまとめるとき、向きが逆の道路はひっくり返る。左右が同じ種類なら見た目は変わらないが、違う種類では、**引いてある道路の歩道が反対側へ移る**。
- そこで、左右が違う種類では、引いてあった道路の向きが逆になるなら、まとめない。2本のまま同じ点を使う。今引いている道路は、まとめてよい。歩道が、続く道路と同じ側に付くため。（提案）
- 「1本につなぐ」も、同じときは灰色にする。
- 右クリックのメニューに「左右を入れ替える」を足す。道路の向きを逆にし、片側だけの歩道を反対側へ移す。左右が同じ種類では灰色にする。場所ごとの変更は、見えている場所に残す。（提案）

## 先に試して分かったこと（2026-12-24）

今のCoreのソースを、リポジトリの外の一時的なプログラムに読み込んで確かめた。

- **帯の並び:** 帯1〜8本を乱数で並べた116,785通りのすべてで、断面の面がすき間なくつながり、全幅も合った。並びを制限しなくても、形は壊れない。幅を30 mまで、縁石と歩道の高さや縁石の幅を0〜1 mまで振った34,982通りでも、同じだった。
- **枝道の付け根:** 枝道のある道路3,000本で、種類だけを差し替えて、付け根と道路のずれを測った。設計速度を40から60 km/hにすると587本で5 cm以上、最大1.02 mずれた。40から20 km/hでは454本、最大0.48 m。坂の丸みの長さが変わるため。歩道の幅だけなら、ずれなかった。
- **付け根の直し方:** 差し替える前の種類で形を覚え、差し替えたあとの種類で `RoadPropagation` を動かすと、3,000本すべてでずれが0になった。1つの道路網で約0.02 ms。
- **図の計算:** `SectionLayout.Build` は1回0.001 ms。描くたびに計算してよい。

Unityの動きは、Task 4の最初に一時的なテストで確かめた。

- コードで変えた種類のアセットを「元に戻す」「やり直す」と、`undoRedoPerformed` より先に `OnValidate` が呼ばれ、道路に作り直しの印が付く。別のしくみは要らない。
- 画面を出さない実行（`-batchmode`）でも `EditorWindow` を開け、欄に値を入れると、すぐに変更の知らせが届く。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. 枝道の付いた道路の種類で、設計速度を変える: 枝道の付け根が道路から離れない（Task 3）。
2. 種類を直したあとのCtrl+Z: 1回で、種類も、動いた枝道も、道路の見た目も戻る（Task 4）。
3. 付属の種類だけを使っている道路網で、初めてコピーする: 引いてある道路の見た目は変わらず、付属のアセットも書き換わらない（Task 4）。
4. 左右が違う種類の道路を、向きが逆の道路とつなぐ、分ける、平行にコピーする: 引いてあった道路の歩道が、反対側へ移らない（Task 2）。
5. 道路を引いている途中、坂などの見本を見ている間に種類を直す: 仮の表示が新しい種類で出直し、消えたままにならない（Task 6）。

---

### Task 1: 種類と断面を直す計算（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Types/SectionEditing.cs`、`RoadTypeNote.cs`、`RoadTypeNoteKind.cs`、`RoadTypeChecker.cs`
- 変更: `RoadType.cs`、`RoadSection.cs`、`SectionBand.cs`、`Section/SectionLayout.cs`
- テスト: `SectionEditingTests.cs`、`RoadTypeCheckerTests.cs`、`SectionLayoutTests.cs`

**受け渡し:**

- 出す: `RoadType Clone()`、`RoadSection Clone()`、`SectionBand Clone()`。どれも、写しを直しても元が変わらない
- 出す: `static class SectionEditing`。渡した断面を直接直し、直せなければ何も変えずに false を返す
  - `bool Insert(RoadSection section, int index, bool isRight)`: `index` の帯の隣に、同じ種類、幅、向きの帯を足す
  - `bool Remove(RoadSection section, int index)`、`bool Move(RoadSection section, int index, int to)`
  - `bool SetKind(RoadSection section, int index, BandKind kind)`: 種類が変わったら、幅を標準の値にする（車線3.0、路肩0.5、中央分離帯1.5、歩道2.0、側溝0.5）
  - `void Mirror(RoadSection section, bool isLeftToRight)`
- 出す: `RoadSection Reversed()`（始点と終点を逆に見た断面の写し）、`bool RoadSection.IsSymmetric`、`bool RoadType.IsSymmetric`（使う断面がすべて左右同じ）
- 出す: `static IReadOnlyList<RoadTypeNote> RoadTypeChecker.Check(RoadSection section)`。`RoadTypeNote` は `Kind`、`BandIndex`、`Actual`、`Limit` を持つ
- 出す: `IReadOnlyList<double> SectionLayout.BandEdges`。帯の境目の位置。左から順に、帯の数 + 1個

境目の線は左の帯の `RightLine` にあるので、並びを逆にするときは1つずらす。逆にした `i` 番目の帯の線は、元の `n − 2 − i` 番目の帯のもの。

- [x] **手順1: 失敗するテストを書く**

```csharp
// Clone: 写しの帯の幅を変える → 元は同じ
// Insert: 街の2車線の2番目（前の車線）の右 → 車線3本、向きは前、幅は3.0。全幅は 14.0
// Remove: 車線が1本の種類の車線 → false で、JSONが同じ。歩道 → 全幅が 9.0
// SetKind: 最後の車線を歩道に → false。路肩を側溝に → 幅 0.5
// Move: 端から外へ → false。隣と入れ替え → 帯の順だけが変わる
// Reversed を2回 → 元と同じJSON。線の種類を帯ごとに変えた断面でも同じ
// Mirror 左→右: 大通りの左の歩道を2.0にする → 右の歩道も2.0、分離帯はそのまま、車線の向きは 前前|後後
//   住宅街（両方向の車線1本）の左に歩道を足す → 右にも歩道
//   同じ向きの車線2本の左に路肩 → 右にも路肩、車線は2本のまま
//   右→左でも、同じ決まり
// IsSymmetric: 付属の5種類 → true。片側だけ歩道、同じ向きの車線だけ、線の色が片側だけ違う → false
//   HasBridge が false なら、高架の断面が違っても true
// Check: 付属の5種類 → 空。車線2.5 → LaneWidth（目安 2.75）。両方向の車線2.8 → 目安 3.0
//   歩道1.5、路肩0.3、縁石10 cm、車線の間の歩道 → それぞれ1件。歩道なしなら、縁石の高さは見ない
// BandEdges: 街の2車線 → 5.5, 3.5, 3, 0, −3, −3.5, −5.5
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `SectionEditing` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路の断面を直す計算と、基準との比較を追加`

---

### Task 2: 左右が違う種類（Core）

**ファイル:**

- 変更: `Network/RoadNetworkEditor.cs`
- テスト: `AsymmetricRoadTests.cs`

**受け渡し:**

- 使う: `RoadType.IsSymmetric`、`DistanceMapper`（向きが逆の写し）、`RoadCorner.Reversed()`
- 変える: `MergeAt`。左右が違う種類で、引いてあった道路の向きが逆になるなら、まとめない。`AddRoad` で今足した道路の向きが逆になるのはよい
- 変える: `CanJoin` と `Join`。同じ条件で `NotFound`
- 出す: `EditResult Reverse(int roadId)`。始点と終点、角の並びを逆にする。上から見た形と高さは変えない。場所ごとの変更、高さの点、付いている枝道は、見えている場所に残す

- [x] **手順1: 失敗するテストを書く**

```csharp
// 種類「片側」: 左だけに歩道2.0。道路の左の端の位置を、道路網から見た座標で比べる
// 既存 (0,0,0)→(100,0,0) の始点から (−50,0,0) へ引く → 1本。歩道は、全体で +Z 側
// 既存2本 (0,0,0)→(100,0,0) と (300,0,0)→(200,0,0) の間を引く → 道路2本で、点を共有。
//   どちらの歩道も、引く前と同じ側。左右が同じ種類なら、今までどおり1本
// JoinEnd で、向きが逆の2本の端を重ねる → 2本のまま、同じ点。向きが同じなら1本
// CanJoin: 向きが逆の2本 → false。Join → NotFound で、JSONが同じ
// Reverse: 角3つ、高さの点2つ、枝道2本、左だけの縁石なし 20〜40 m の道路
//   → 上から見た形と高さは 1e-6 以内で同じ、枝道の位置も同じ、歩道は反対側、縁石なしは同じ場所
//   2回続ける → 元と同じ形。輪、自分の途中に付いた端 → 付いたまま。ない番号 → NotFound
// 片側の種類の道路を、分ける、平行にコピーする（逆向きでない）→ 歩道は同じ側
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `Reverse` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0（今までのまとまり方のテストは、変えずに通る）
- [x] **手順5: コミット** `左右が違う種類の道路をまとめても、歩道の側が変わらないようにする`

---

### Task 3: 種類を直したあとに道路を合わせる（Core）

**ファイル:**

- 変更: `Network/RoadNetworkEditor.cs`、`Network/RoadPropagation.cs`、`Tidying/RoadSplitter.cs`
- テスト: `RoadTypeChangeTests.cs`、`RoadSplitTests.cs`

**受け渡し:**

- 出す: `EditResult TypeChanged(RoadType before)`（`RoadNetworkEditor`）。`before` は直す前の種類の写し。その番号を使う道路の、枝道の付け根と場所ごとの変更を、新しい形に合わせる。`ChangedRoadIds` には、その種類を使う道路と、付いてきた道路が入る。種類が消えていれば、代わりの種類の形に合わせる
- 変える: `RoadPropagation` は、前の形を作るときだけ `before` を使う

あわせて、「まとめて整える道具」で見送った縁石の不具合を直す。`CutRanges` で、元の範囲が切れ目の先まで続くなら、範囲の端に、切り分けたあとの道路の長さをそのまま入れる。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 坂のある道路（角2つ）に枝道。種類の設計速度を40→60にして TypeChanged(写し)
//   → 枝道の端が道路の上にある（AssertAttached）、ChangedRoadIds に両方が入る
//   枝道の先に、もう1本の枝道 → それも付いてくる
// 乱数の道路300本で、速度と幅を変える → 付け根のずれ 1e-6 以内、Validator の問題0
// 種類が変わっていない → 道路網のJSONが同じ。その種類を使う道路がない → ChangedRoadIds は空
// 種類を一覧から消して TypeChanged → 枝道は、幅4 mの代わりの道路の上にある
// 場所ごとの変更 20〜40 m → 残る
// Split: 縁石なし 20〜80 の道路を、カーブの途中と 50 m で分ける
//   → 前半の範囲の終わりが前半の道路の長さと等しい（==）。切れ目の手前 0.1 m の縁石の高さは、車道と同じ
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `TypeChanged` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `種類を直しても、枝道が道路から離れないようにする`

---

### Task 4: 種類のアセットを作る、直す、消す（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Types/RoadTypeStore.cs`
- テスト: `Pkg/Tests/Editor/RoadTypeStoreTests.cs`

**受け渡し:**

- 使う: `SectionEditing`、`RoadNetworkEditor.TypeChanged`、`RoadNetworkComponent.Edit`
- 出す: `static class RoadTypeStore`
  - `bool CanEdit(RoadTypeAsset asset)`: `Packages/com.eyunya11.roadgenerator/` の外にあり、`AssetDatabase.IsOpenForEdit` が true
  - `RoadTypeAsset Copy(RoadNetworkComponent component, string typeId)`: 「種類の置き場所」の手順で作る。名前が重なれば「のコピー 2」とする
  - `bool Change(RoadTypeAsset asset, string undoName, Func<RoadType, bool> edit)`: 写しに `edit` を行い、true が返り、`IsValid` なら反映する。開いているすべての道路網に `TypeChanged` を行う。Ctrl+Zでは、まとめて1回で戻る
  - `int CountUses(string typeId)`: 開いているシーンで、その種類を使う道路の本数
  - `void Delete(RoadNetworkComponent component, RoadTypeAsset asset)`: 一覧から外し、`AssetDatabase.MoveAssetToTrash` へ渡す
- 出す: `static string Folder`（既定は `Assets/RoadGenerator`）。テストで差し替える

`Change` は、道路網を `Undo.RecordObject` で記録してから `Edit` を呼ぶ。編集できない版の道路網は飛ばす。作り直すのは、変わった道路だけ。

- [x] **手順1: Unityの動きを確かめる** 一時的なテストで、「先に試して分かったこと」の2つを確かめ、結果をこの計画書に書く。`OnValidate` が呼ばれなければ、`Undo.undoRedoPerformed` で道路網に `MarkDirty` を呼ぶ小さな型を足す
- [x] **手順2: 失敗するテストを書く**

```csharp
// 種類が空の道路網に道路を2本 → Copy("city-two-lane")
//   → 一覧が Folder にでき、6種類。道路の TypeId は同じで、メッシュの大きさも同じ
//   → 付属の一覧とアセットのファイルの中身は同じ
//   続けて Copy → 同じ一覧に足され、名前は「…のコピー 2」、Id は別
//   もう1つの道路網から Copy → 同じ一覧を使う
//   自分の一覧を指す道路網 → その一覧に足す。Folder には一覧を作らない
// CanEdit: 付属 → false。コピー → true
// Change: 歩道を5 mに → その種類の道路だけが作り直され、メッシュの幅が広がる。ほかの道路の部品は同じもの
//   設計速度を60に → 枝道の端が動く。PerformUndo 1回 → 種類、枝道、メッシュの幅が元どおり。PerformRedo でも同じ
//   道路網が2つ → 両方が変わり、Undo 1回で両方が戻る。edit が false → 何も記録しない
//   新しい版の道路網がある → 例外が出ず、その道路網は変わらない
// CountUses: 道路網2つに3本 → 3。Delete → 一覧から消え、アセットのファイルもなく、道路は Problems に出る
```

- [x] **手順3: 失敗を確かめる** Unityのテスト → `RoadTypeStore` がないというコンパイルエラー
- [x] **手順4: 書く**
- [x] **手順5: 成功を確かめる** Unityのテスト → 失敗0。テストのあとに `Assets/` に残るものがない
- [x] **手順6: コミット** `道路の種類をコピーし、直すと引いた道路も変わるようにする`

---

### Task 5: 断面の図（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Types/SectionDiagram.cs`、`Pkg/Editor/Types/RoadTypeText.cs`
- テスト: `Pkg/Tests/Editor/SectionDiagramTests.cs`

**受け渡し:**

- 使う: `SectionLayout.Build(section, true)` の `Strips`、`Lines`、`BandEdges`
- 出す: `sealed class SectionDiagram : VisualElement`。`void Show(RoadSection section, int selected)`、`int BandAt(float x)`、`event Action<int> BandClicked`
- 出す: `static class RoadTypeText`。帯の種類、向き、線、色、目安の日本語の名前と文。目安には出典の条を付ける

全幅が欄に収まるように横の縮尺を決め、上に道路10 m分を上から見た図、下に断面を描く。横の縮尺は、2つの図でそろえる。断面の高さは3倍に強調し、そう書く。（提案）幅が狭くて数字が入らない帯では、数字を省く。色は、付属の材質と同じ考えの固定の色にする。選んだ帯は枠で示す。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 幅 400 px に街の2車線（全幅 11 m）→ BandAt: 左端の近く → 0、中央の少し左 → 2、中央の少し右 → 3、外 → −1
// 左右が違う断面 → 左の歩道の外側が図の左端
// 高さ 200 px で描く → generateVisualContent が例外なく動く（付属の5種類、中央分離帯のある種類、側溝のある種類）
// クリックを送る → BandClicked に番号が来る
// RoadTypeText: BandKind、LaneDirection、LineStyle、LineColor、RoadTypeNoteKind のすべての値に、空でない別々の文
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `SectionDiagram` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: コミット** `道路の種類の断面を、図で見せる部品を追加`

---

### Task 6: 種類を作る画面（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Types/RoadTypeWindow.cs`、`Pkg/Editor/Types/BandPanel.cs`
- 変更: `Pkg/Editor/Drawing/RoadDrawingOverlay.cs`（ボタン）、`Pkg/Editor/Editing/RoadMenu.cs`（「左右を入れ替える」）、`UnityProject/Assets/Tools/Editor/ScenePhotographer.cs`
- テスト: `Pkg/Tests/Editor/RoadTypeWindowTests.cs`、`RoadMenuTests.cs`、`RoadDrawingOverlayTests.cs`

**受け渡し:**

- 使う: `RoadTypeStore`、`SectionDiagram`、`SectionEditing`、`RoadTypeChecker`、`RoadNetworkEditor.Reverse`
- 出す: `sealed class RoadTypeWindow : EditorWindow`。`static RoadTypeWindow Open(RoadNetworkComponent component, string typeId)`、`static Func<string, bool> Confirm`（消す前の確かめ。テストで差し替える）

画面の相手は、開いたときの道路網。なくなったら、選んでいるものかシーンの最初の道路網に替える。1つもなければ「道路網を作ってください」と出す。

直したあとは `RoadDrawingTool.Active` の `Refresh` を呼び、引いている途中の仮の表示と見本を、新しい種類で作り直す。Ctrl+Zのあとも、画面の欄と図を読み直す。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// Open → 一覧に種類がすべて並び、付属には「（付属）」が付く。付属を選ぶ → 欄は使えず、理由の文が出る
// 「コピーして作る」→ 一覧が1つ増え、それが選ばれ、欄が使える。RoadDrawingSettings.TypeId も新しい種類
// 帯を選んで幅を4に → 種類と道路のメッシュが変わる。1000 → 30。負の数 → 0.1。数字でない → 元のまま
// 「右に足す」「左へ」「消す」→ 図の帯の数と順が変わる。足したあとは、足した帯が選ばれている
//   車線が1本だけの種類 → 「消す」と、種類の欄が使えない
// 「左を右に写す」→ 右側が変わる
// 高架で「専用の断面を使う」を入れる → 地面と同じ帯。高架の幅を変える → 地面は同じ。切って入れ直す → 幅は残る
// 名前を変える → 引く道具の「種類」の一覧にも出る。空にする → 元の名前のまま
// PerformUndo → 欄と図が元の値になる
// 「消す」: Confirm の文に「3本」と、閉じているシーンは数えていないことが入る。false → 残る。true → 消え、道路は灰色の道路になる
// 引いている途中に幅を変える → 仮の表示が残り、幅が新しい。坂の見本を見ている間 → 見本が残り、「決める」で反映できる
// 道路網を消す → 画面は例外を出さない
// RoadMenu: 片側の種類 → 「左右を入れ替える」で歩道が反対側へ移り、Undo 1回で戻る。付属の種類 → 灰色
// 道具の欄の「種類を作る・直す」→ 今の種類を選んで画面が開き、引く道具は続いている
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `RoadTypeWindow` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [ ] **手順5: 見た目を確かめる** 画面の写真（付属の種類、中央分離帯のある種類、片側だけ歩道の種類）と、片側だけ歩道の道路の写真を撮って見る
- [ ] **手順6: コミット** `断面の図を見ながら、道路の種類を作る画面を追加`

---

### Task 7: 仕上げ

**ファイル:** `docs/claude/progress.md`、`CLAUDE.md`、`docs/claude/specs/2026-12-24-hand-drawn-road-design.md`

- [ ] **手順1: 全部を確かめる** `dotnet test`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順2: 資料を直す** `progress.md` に、画面と `RoadTypeStore` の使い方、後半でやることを書き、直した見送りの点を消す。設計書の「道路の種類を作る画面」に決まりを写し、「作る順番」の5つ目を前半と後半に分ける。`CLAUDE.md` は100行以内に収める
- [ ] **手順3: コミット** `種類を作る画面の資料を更新`
- [ ] **手順4: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順5: PRを作る** ユーザーに、次の6つの確認を頼む

  1. 付属の種類をコピーして、自分の種類で道路を引けること。
  2. 図の帯を選んで直す流れが、分かりやすいこと。図が見やすいこと。
  3. 種類を直すと、引いてある道路も変わること。Ctrl+Zで戻せること。
  4. 片側だけに歩道がある種類を作れること。「左右を入れ替える」が思ったとおりになること。
  5. 目安の文が、邪魔にならず役に立つこと。
  6. 種類を消すときの確かめ方と、消したあとの灰色の道路が分かりやすいこと。
