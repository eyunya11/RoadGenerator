# まとめて整える道具 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [x]`）に記録する。

**目標:** 引いた道路を、まとめて整えられるようにする。道路を分ける・つなぐ（T1）、坂を整える（T3）、まっすぐにする（T4）、2つの端をカーブでつなぐ（T5）、平行にコピーする（T6）。決める前に、できあがりと勾配の変化を見せる（T10）。

**仕組み:** 計算はCoreの `Tidying/` に置く。Unity側は、今の「道路を引く」道具の欄にボタンを足すだけで、道具の切り替えはない。ボタンを押すと、写しに操作したできあがりを仮の表示で見せ、「決める」で本物に1回だけ行う。

**使うもの:** Unity 6000.3.16f1（`Overlay`、UI Toolkitの `generateVisualContent`、`Undo`）、Unity Test Framework、C# 9.0

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の4つ目「まとめて整える道具」を扱う。

**ここで作らないもの:** 種類を作る画面。経路の自動選択（T9）、格子（T7）、交差点。地形に合わせた坂。T5の中間点（つないだあとに、角をつかんで直せるため）。

## 全体の制約

- 名前空間とアセンブリ名は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型、ファイル名は型名と同じ。privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`）。Coreのテストは `tests/RoadGenerator.Core.Tests/`、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- 長さはメートル、角度はラジアン、勾配は比（5 %なら0.05）、座標は倍精度。Yが上の左手系。Coreに渡す位置は、道路網から見た位置（ローカル座標）にする。
- 画面の文は日本語。CS2やMODの文章、画像、コードは使わない。
- ブランチは `feature/road-tidying`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドをGit Bashから実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら、閉じてもらう。勝手に終了させない。** 以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityのテストのあとにできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。
- Unity側の編集は、必ず `RoadDrawingTool.Commit` を通す（写しで試し、成功したときだけCtrl+Zの記録を付ける）。

## 操作の決まり

### すぐに行うもの（右クリックのメニュー）

| 項目 | 出る所 | 動き |
|---|---|---|
| ここで分ける | まっすぐな所と、ふつうのカーブの上 | その場所で2本に分ける。形は変わらないので、見本は出さない（提案） |
| 1本につなぐ | 端。同じ種類の2本だけがつながっているとき | 端をなくして1本にする。一直線なら点は残らず、折れていれば角になる |

- 細かく直したカーブ（制御点で直したカーブ）の途中では、分けられない。先に「元のカーブに戻す」を使う。（提案）
- 分けた所は、ひとりでにはまとまらない（設計書どおり）。戻すときは「1本につなぐ」を使う。

### 見本を見て決めるもの（道具の欄のボタン）

選んでいる間、欄に「まとめて整える」のボタンが4つ出る。使えないボタンは灰色にし、理由を出す。

| ボタン | 選ぶもの | 変えられること |
|---|---|---|
| 坂を整える | 区間 | 形、なだらかにする長さ、真ん中の高さ |
| まっすぐにする | 区間 | なし |
| 端をつなぐ | 1本だけが使っている端を2つ | なし。両側の種類が同じならその種類、違えば「種類」の欄のもの |
| 平行にコピー | つながった道路 | 横の間隔（0で自動）、左右、高さの差、向き、種類 |

**区間**の決め方:

- 点（端か角）を2つだけ選ぶ: その2点の間。別の道路の点なら、端でつながる道路をたどる。道すじがいくつもあれば、道路の本数が少ないほう、同じなら短いほうを使う。
- 道路だけを選ぶ: 枝分かれせず1本につながっていれば、その端から端まで。
- 途中に、ほかの道路に付いた端がある区間は使えない。その端の位置と高さは、相手の道路で決まるため。

**見本を見ている間**の動き:

| 入力 | 動き |
|---|---|
| 欄の数字や形を変える | 見本を作り直す |
| Enter、「決める」 | 本物に行う。Ctrl+Zでは1回で戻る |
| Esc、「やめる」 | 元に戻す。選んだものはそのまま |
| Sceneで左か右を押す、選んだものが変わる、元に戻す、道具を替える | 見本をやめる。左と右は、そのまま普段の動きをする（提案） |

欄には、いちばん急な勾配の前後（例: `いちばん急な勾配 8.2 % → 5.2 %`）と、道路に沿った高さのグラフを出す。前は灰色、後はオレンジの線。（グラフは提案）

### 坂の形

区間の両端の高さは変えない。区間の中の角と端は、すべて新しい坂の上に載せる。

| 形 | 動き |
|---|---|
| 一定の勾配 | 両端をまっすぐ結ぶ |
| 両端をなだらかに | 両端の勾配を0にする |
| 山なり・くぼみ | 真ん中の点を、指定した高さだけ上げる。負の数ならくぼむ。角が丸まる分、実際の頂上は少し低い |
| 隣の道路に合わせる | 両端の勾配を、区間のすぐ外の道路と同じにする。隣がない側は、なだらかにしない |

「なだらかにする長さ」は、端から坂の折れ点まで。0なら自動で、設計速度の基準を満たすいちばん短い長さにし、区間の4分の1を超えない。

## データの変更: 高さの点

坂を整えるには、角のない所で勾配を変える必要がある。角を足す方法は使えない。「いつも最大」の角は間の直線を分け合うので、途中に角を足すと、前後のカーブが変わるため。

そこで、上から見た形に影響しない「高さの点」を道路に持たせる。

- `Road.Heights`。中身は、始点からの距離と、高さ。今までの道路では空になる。
- 高さの点は、つかめない。消すときは「一定の勾配」を使う。Sceneには、小さなひし形の印だけを出す。（提案）
- 道路の端や角の高さが変わったら、その前後の高さの点も、間を取った分だけ一緒に動く。道路を丸ごと上げれば、同じだけ上がる。
- 角の数が変わったとき（曲げる、角を消す、つなぐ、分ける）は、高さの点の高さを変えない。
- 保存データの版を1から2に上げる。高さの点を初めて入れたときに2にし、それまでは1のままにする。古い版の道具で開いても、高さの点を黙って捨てないようにするため。

## 先に試して分かったこと（2026-12-24）

今のCoreのソースを、リポジトリの外の一時的なプログラムに読み込んで確かめた。

- **分ける（上から見た形）:** 円弧の途中で切り、同じ半径の角2つに置き換えた。乱数の道路4,000本のうち29本で、形が1 cm以上変わり、最大2.1 mずれた。短すぎる円弧（0.5度未満）が直線になり、空いた長さで隣のカーブが広がるため。半径が変わった角を元の半径で固定すると、12本、最大13 cmに減った。坂のある別の4,000本でも、34本が13本、最大17 cmになった。「いつも最大」の角だけを固定したときは、1.3 mのずれが残った。「数字で固定」の角も、隣に押されて縮んでいれば、空いた長さで広がるため。残ったずれは、ほぼ直線のカーブ（半径がおよそ7,000 m以上）を分けたもの。
- **分ける（高さ）:** 単純に切ると、20,000本のうち3,749本で5 cm以上、最大66 cm変わった。坂の丸みの途中で切れるため。切り口での勾配に合わせて高さの点を置くと、5 cm以上は4本、最大9 cmになった。
- **坂の丸み:** 今は、勾配が変わらない角があるだけで、近くの丸みが短くなる。長さ150 m、高さ6 mの坂を「両端をなだらかに」し、折れ点から4 mの所に角があると、35 mの丸みが8 mになった。勾配の変わらない点を計算から外すと、35 mのままになった。
- **端をつなぐ:** 角2つの位置は、接線の長さを `u`、角どうしの間を `2u` とした2次方程式で決まる。乱数の20,000組のうち、延長線が前で交わらない15,175組では、すべて解があった。前で交わる4,825組のうち314組では、角1つだと半径が10 m未満なのに、角2つなら10 m以上になった。
- **制御点のカーブの平行コピー:** 今の `ParallelLine` は、いちばん急な所の半径の円弧に置き換える。間隔13 mで、平均4.8 m、最大18.6 mずれた。制御点の長さを、外側か内側かに合わせて伸び縮みさせると、平均0.3 m、最大2.4 mになった（いちばん急な所の半径が18 m以上のカーブで比べた）。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. 高さの点を入れたあとに、端を上げる、道路を延ばす、つなぐ、分ける、丸ごと動かす: 坂に段や、こぶができない（タスク1、2）。
2. 向きが逆の道路が混ざった区間: 坂の上下や、コピーの左右が逆にならない（タスク3、4、6）。
3. 枝道の付いた道路を分ける、枝道の付け根ちょうどで分ける: 枝道は動かず、つながったまま（タスク2）。
4. 見本を見ている間に、選択の変更、Ctrl+Z、道具の切り替え: 仮の表示が残らない（タスク7）。
5. 版1の道路網: 今までどおり開け、高さの点を入れるまで版は変わらない（タスク1）。

---

### Task 1: 高さの点（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Network/RoadHeight.cs`
- 変更: `Road.cs`、`RoadNetwork.cs`、`RoadNetworkDiff.cs`、`RoadNetworkValidator.cs`、`RoadNetworkEditor.cs`、`RoadPropagation.cs`、`RoadShapeBuilder.cs`、`Shape/ProfileSolver.cs`
- テスト: `ProfileSolverTests.cs`、`RoadNetworkEditorTests.cs`、`RoadNetworkDiffTests.cs`、`RoadNetworkValidatorTests.cs`

**受け渡し:**

- 出す: `[Serializable] class RoadHeight { double Distance; double Height; bool IsFinite; RoadHeight Clone() }` と、`Road.Heights`（`List<RoadHeight>`。並び順は問わない）
- 変える: `ProfileSolver.Solve(PlanCurve plan, double startHeight, IReadOnlyList<RoadCorner> corners, IReadOnlyList<RoadHeight> heights, double endHeight, DesignStandard standard)`
  - 端、角、高さの点を、距離の順に並べて坂の折れ点とする
  - 道路の外の点と、端か角から1 cm以内の点は使わない
  - 前後で勾配が変わらない点は、丸みを付ける前に外す
- 変える: `RoadNetwork.CurrentVersion` を2にする。新しい道路網は版1で始め、高さの点が入った編集で2に上げる
- 出す: `EditResult Reshape(IReadOnlyDictionary<int, Vec3> nodes, IReadOnlyDictionary<int, RoadLine> lines)`（`RoadNetworkEditor`）。端の位置と、道路ごとの角と高さの点を、1回でまとめて置き換える。渡した高さの点は、そのまま使う。`Move` と同じく、`RoadPropagation` は最後に1回だけ動かす
- 出す: `sealed class RoadLine { IReadOnlyList<RoadCorner> Corners; IReadOnlyList<RoadHeight> Heights }`（`Network/`）

`RoadPropagation` は、場所ごとの変更と同じ `DistanceMapper` で、高さの点の距離を直す。角の数が同じなら、高さも直す。足す量は、端と角だけを結んだ折れ線の、前と後の高さの差とする。`MergeAt` でまとまるときは、距離だけを直す。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 街の2車線（40 km/h。丸みは35 m以上、半径450 m）。道路 (0,0,0) (200,0,0)、高さの点 (100, 4)
//   → 高さは 0 m で 0、50 m で 2、100 m で 3.64、200 m で 0。いちばん急な勾配は 4 %
// 高さの点が空 → 今までの ProfileSolver のテストがすべて同じ結果
// 高さの点を結ぶ坂の上に、勾配の変わらない角を足す → HeightAt が 1e-6 以内で同じ
// 距離が負、道路より長い、角から 5 mm → 使われない
// 高さの点 (100,4) の道路で:
//   両端と角を MovePoints で (0,2,0) → 高さの点は 6
//   終点だけを MovePoints で (0,2,0) → 高さの点は 5（真ん中なので半分）
//   始点側へ 50 m 延ばす → 距離 150、高さ 4
//   途中に AddCorner → 高さの点の高さは 4 のまま
//   同じ種類の道路を端に引いてまとまる、向きが逆でまとまる → 同じ場所、同じ高さ
//   平行移動 (20,0,5) → 距離も高さも同じ
// Diff: 高さの点だけが違う → 変わった道路に入る。Validator: NaN → InvalidNumber
// 版: 版1の道路網に AddRoad → 版1のまま。高さの点を入れる Reshape → 版2。版3 → NewerVersion
// Reshape: 2本の角と、共有する端を同時に置き換える → 枝道が付いてくる。短すぎれば TooShort で、何も変わらない
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `RoadHeight` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` と、Unityのテスト（保存と読み込み、`RoadNetworkComponent` の作り直し）→ 失敗0
- [x] **手順5: コミット** `道路に高さの点を持たせ、坂の折れ点を角とは別に決められるようにする`

---

### Task 2: 分ける、つなぐ（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Tidying/RoadSplitter.cs`（形の計算）
- 変更: `RoadNetworkEditor.cs`
- テスト: `RoadSplitTests.cs`

**受け渡し:**

- 使う: `Road.Heights`、`HeightProfile.KeyDistances`、`GradeAt`
- 出す: `EditResult Split(int roadId, double distance)`（`RoadNetworkEditor`）。前半が元の番号を残し、`EditResult.RoadId` に後半の番号を入れる
  - 端から0.5 m未満なら `TooShort`、制御点で直したカーブの途中なら `NotFound`
  - 種類と当たり判定は、両方に写す。場所ごとの変更は、切れ目で分ける
  - 枝道の端は、同じ場所のまま、付いている側の道路と距離に直す。切れ目から1 cm以内なら、新しい端を共有させる
- 出す: `EditResult Join(int nodeId)`。端が2つだけ集まり、種類と当たり判定が同じで、折り返しでも輪でもなく、ほかの道路に付いていないときだけ成功する。ほかは `NotFound`。継ぎ目が一直線で坂の上にあれば、角を残さない
- 出す: `bool CanJoin(int nodeId)`

円弧の途中で分けるときは、切れ目での接線を使い、前後に同じ半径の固定の角を1つずつ作る。分けたあとに形を作り直し、半径が1 cmより大きく変わった角は、決め方によらず元の半径で固定する。坂の丸みの途中で分けるときは、前後の丸みの真ん中に高さの点を置き、切れ目の高さと勾配に合わせる。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 比べ方: 分ける前後の道路を1 mごとに比べる。上から見たずれと、高さのずれ
// 直線、直線とカーブの境目、円弧の途中 → どちらも 1 cm 以内
// 高さの点 (100,4) の道路を、丸みの途中の 95 m で分ける → 高さのずれ 1 cm 以内
// 乱数の道路 500 本（角0〜5、半径は最大と固定、勾配 ±6 %）→ 上からも高さも 20 cm 以内、1 cm を超えるのは 1 % 以下
// 端から 0.4 m → TooShort。Free のカーブの途中 → NotFound。どちらも道路網はJSONで同じ
// 枝道が 30 m に付く道路を 50 m と 10 m で分ける → 枝道の位置は同じ。後半なら距離は 20
// 枝道の付け根ちょうど（30 m）で分ける → 3本が同じ点を使う
// 自分自身の途中に付いた端がある道路、輪 → 位置は同じで、付いたまま
// 場所ごとの変更 20〜60 を 50 m で分ける → 前半 20〜50、後半 0〜10
// 分けた端を MovePoints で動かす、JoinEnd を呼ぶ → 2本のまま
// Split のあとに Join → 道路1本、形は元と 1 cm 以内。直線で分けたなら角も増えない
// Join: 種類が違う、3本集まる、当たり判定が違う、折り返し → NotFound。向きが逆の2本 → 成功
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `Split` がないというコンパイルエラー
- [x] **手順3: 書く** `Join` は、`MergeAt` の中身を共有させる
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路を分ける操作と、1本につなぐ操作を追加`

---

### Task 3: 区間と、まっすぐにする（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Tidying/RoadPath.cs`、`RoadPathPart.cs`、`RoadTidying.cs`、`RoadProfile.cs`
- 変更: `Network/EditError.cs`（`NoPath`、`AttachedEnd` を足す）
- テスト: `RoadPathTests.cs`、`RoadStraightenTests.cs`、`RoadProfileTests.cs`

**受け渡し:**

- 使う: `RoadSelection`、`RoadIndex`、`Reshape`
- 出す: `sealed class RoadPath { IReadOnlyList<RoadPathPart> Parts; double Length; bool CoversWholeRoads }`、`static EditError TryFind(RoadIndex index, RoadSelection selection, out RoadPath path)`
- 出す: `sealed class RoadPathPart { int RoadId; bool IsReversed; double Start; double End }`。`Start` と `End` は道路の始点からの距離。角までの区間では、その角のカーブの真ん中
- 出す: `static EditResult RoadTidying.Straighten(RoadNetworkEditor editor, RoadPath path)`。途中の角と高さの点を消し、共有する端を直線の上へ、元の長さの割合で並べる。高さも両端を結ぶ直線にする。区間の両端の点は変えない
- 出す: `sealed class RoadProfile { IReadOnlyList<double> Distances; IReadOnlyList<double> Heights; double SteepestGrade; double Length }`、`static RoadProfile Along(RoadNetwork network, IRoadTypeSource types, IReadOnlyList<RoadPathPart> parts)`。グラフ用に、道路全体を200点で測る

- [x] **手順1: 失敗するテストを書く**

```csharp
// TryFind: 道路1本 → 端から端。角1と角3 → その間。離れた2本 → NoPath。点1つ、点3つ → NoPath
//   種類の違う3本が一列、真ん中だけ向きが逆 → 3つの部分、真ん中は IsReversed、長さは合計
//   3本が1点に集まる枝分かれを道路で選ぶ → NoPath。両端の点を2つ選ぶ → その2本だけ
//   2本が共有する端が、ほかの道路の途中に付いている → AttachedEnd。輪1本 → 1つの部分
// Straighten: (0,0,0) (50,0,0) (50,2,50) → 角なし、長さ 70.71、勾配は一定
//   角4つの道路の角1と角3の間 → 角2だけが消え、角0、1、3 は位置も決め方も同じ
//   2本の道路 → 共有する端が直線の上に来て、その端につながる3本目も付いてくる
//   枝道の付いた道路 → 枝道の付け根が、新しい道路の上にある
// Along: 高さの点 (100,4) の200 mの道路 → SteepestGrade 0.04。IsReversed → 高さの並びが逆で、勾配の符号も逆
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `RoadPath` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `選んだ区間を探す計算と、まっすぐにする操作を追加`

---

### Task 4: 坂を整える（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Tidying/SlopeKind.cs`、`SlopePlan.cs`
- 変更: `RoadTidying.cs`
- テスト: `RoadSlopeTests.cs`

**受け渡し:**

- 使う: `RoadPath`、`Reshape`、`DesignStandard`
- 出す: `enum SlopeKind { Even, EaseEnds, Hill, MatchNeighbours }`
- 出す: `sealed class SlopePlan { SlopeKind Kind; double EaseLength; double Rise }`。`EaseLength` は0なら自動
- 出す: `static EditResult RoadTidying.Slope(RoadNetworkEditor editor, RoadPath path, SlopePlan plan)`

折れ点の置き方。区間の長さを `L`、両端の高さを `h0` と `h1`、両端で合わせる勾配を `g0` と `g1`（進む向き）、なだらかにする長さを `a` とする。

- `EaseEnds` と `MatchNeighbours`: `a` に高さ `h0 + g0·a`、`L − a` に高さ `h1 − g1·a`。間の勾配は `g = (h1 − h0 − (g0 + g1)·a) ÷ (L − 2a)`。隣がない側には、折れ点を置かない
- `Hill`: `L ÷ 2` に、両端を結ぶ直線より `Rise` 高い点
- 自動の `a`: 両端とも `2a ≥ max(丸みの最短の長さ, 丸みの半径 × |g − 端の勾配|)` になる、いちばん短い値。なければ `L ÷ 4`。基準は、区間の中でいちばん設計速度が高い種類のもの
- 折れ点は、その場所の道路の高さの点にする。共有する端から1 cm以内なら、端の高さにする。区間の中に前からある高さの点は消し、外のものは残す
- 隣の勾配: 角で終わる区間では、同じ道路のすぐ外。道路の端では、つながる道路のうち、いちばんまっすぐ続くもの

- [x] **手順1: 失敗するテストを書く**

```csharp
// 道路 (0,0,0) (150,6,0)。Even → 高さの点なし、勾配 4 %
// EaseEnds、自動 → 高さの点 (17.5, 0) と (132.5, 6)。0 m と 150 m の勾配は 0、75 m の高さは 3、いちばん急な勾配は 5.217 %
// EaseEnds、長さ 30 → 折れ点は 30 と 120。長さ 100（長すぎる）→ 4分の1の 37.5 に抑える
// Hill、200 m の平らな道路に +4 → 100 m の高さ 3.64。−4 → −3.64
// MatchNeighbours: 手前が 3 % の上り、先が平ら → 両端の勾配が 0.03 と 0。隣がない → 高さの点なし
// カーブの途中に折れ点が来る L字の道路 → 上から見た形は 1e-9 以内で同じ
// 真ん中だけ向きが逆の3本 → 進む向きに見て、1本のときと高さが 1 cm 以内で同じ
// 角1から角3まで → 区間の外の高さと高さの点は同じ
// 枝道の付いた道路 → 枝道の付け根の高さが、新しい坂の上にある
// 2回続けて使う → 結果が同じ。Even を使うと、高さの点がなくなる
// Rise や EaseLength が NaN → NotFinite
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `SlopePlan` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `坂を整える操作を追加`

---

### Task 5: 2つの端をカーブでつなぐ（Core）

**ファイル:**

- 変更: `RoadTidying.cs`、`EditError.cs`（`TooSharp` を足す）
- テスト: `RoadConnectTests.cs`

**受け渡し:**

- 出す: `static EditResult RoadTidying.Connect(RoadNetworkEditor editor, int firstNodeId, int secondNodeId, string typeId)`。道路は `AddRoad` で足すので、種類が同じなら前後の道路と1本にまとまる。角はどれも「いつも最大」
- 出す: `static bool RoadTidying.CanConnect(RoadNetwork network, int nodeId)`。1本だけが使い、ほかの道路に付いていない端

`p`、`q` を端の位置、`a`、`b` を道路が延びる向き（長さ1）とする。

1. 2つの端が向き合い、同じ直線の上にあるなら、角を置かない。延長線が両方とも前で交わるなら、交点に角を1つ置く。
2. 角1つの半径が設計速度の基準に足りず、角2つのほうが大きいとき、または前で交わらないときは、`p + a·u` と `q + b·u` に角を置く。`u` は `|q − p + (b − a)·u| = 2u` の正の解。
3. できた角のどれかが折り返し（178度を超える）なら `TooSharp`。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 端 (50,0) が +X 向き、端 (100,50) が −Z 向き → 角1つ (100,0)、半径 50
// 端 (50,0) と (50,40) がどちらも +X 向き → 角2つ (70,0) (70,40)、半径 20
// 端 (50,0) が +X 向き、(150,40) が −X 向き → 角2つ (79,0) (121,40)
// 端 (50,0) が +X 向き、(150,0) が −X 向き → 角なしの直線
// 端 (50,0) が +X 向き、(51,60) が −Z 向き → 角1つでは半径が約 1 m なので、角2つ
// 種類が同じ → 3本が1本にまとまる。違う → 道路3本で、点を共有
// 同じ道路の両端 → 輪になる。高さが違う端 → 両端の高さは同じ
// つなぎ目での向きのずれ → 0.1 度以内（乱数の 500 組）
// 枝道の付け根、2本が使う端、同じ点を2回 → NotFound
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `Connect` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `2つの端をカーブでつなぐ操作を追加`

---

### Task 6: 平行にコピーする（Core）

**ファイル:**

- 作成: `Pkg/Runtime/Core/Tidying/CopyPlan.cs`
- 変更: `RoadTidying.cs`、`Drawing/ParallelLine.cs`
- テスト: `RoadCopyTests.cs`、`RoadDrawingTests.cs`

**受け渡し:**

- 使う: `RoadPath`（道路全体の区間だけ）、`ParallelLine`
- 出す: `sealed class CopyPlan { double Gap; double Height; bool IsReversed; string TypeId }`。`Gap` は中心線の間隔で、区間の進む向きの右が正。`TypeId` が空なら元と同じ
- 出す: `static EditResult RoadTidying.CopyParallel(RoadNetworkEditor editor, RoadPath path, CopyPlan plan)`
- 変える: `ParallelLine` は、制御点で直した角を制御点のまま写す。角の点からカーブの端までの長さを、外側なら `間隔 × tan(曲がる角度 ÷ 2)` だけ伸ばし、内側なら縮める。制御点の長さも同じ割合で変える。長さが0.5 m未満になるときは、今までどおり円弧にする

コピーするのは、形、高さ、高さの点、当たり判定の有無。場所ごとの変更は写さない。（提案。まだ画面から作れないので、種類を作る画面のときに決め直す）

- [x] **手順1: 失敗するテストを書く**

```csharp
// 道路 (0,0) (50,0) (50,50)、角は半径20。Gap 10 → (0,-10) (60,-10) (60,50)、半径 30。Gap −10 → (40,10)、半径 10
// Height 5 → すべての点と高さの点が +5。元の道路は変わらない
// IsReversed → 始点と終点が入れ替わり、同じ場所
// 種類の違う2本が一直線、2本目は向きが逆 → 2本とも同じ側にでき、端を共有する
// 高さの点 (100,4) の道路 → コピーの同じ所の高さも 4
// 制御点の角（いちばん急な所の半径 18 m 以上）、間隔 13 → 間隔のずれ 2.5 m 以内（乱数の 300 本）
// Gap 0 で Height 0 → NotFound。NaN → NotFinite。無い種類 → UnknownType。どれも道路網は同じ
// 2本同時に引くときの今までのテスト → 同じ結果
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `CopyPlan` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路を平行にコピーする操作を追加`

---

### Task 7: 見本を見て決める仕組みと、道具の欄（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Tidying/TidyKind.cs`、`RoadTidier.cs`、`TidyPanel.cs`
- 変更: `Editor/Drawing/RoadDrawingTool.cs`、`RoadDrawingOverlay.cs`、`RoadDrawingSettings.cs`、`DrawingText.cs`
- テスト: `RoadTidyTests.cs`（`RoadEditingFixture` を使う）

**受け渡し:**

- 使う: `RoadTidying`、`RoadPath.TryFind`、`RoadEditing.Preview`、`RoadDrawingTool.Commit`、`ShowPreview` と `EndPreview`
- 出す: `enum TidyKind { Slope, Straighten, Connect, Copy }`
- 出す: `public sealed class RoadTidier`（`RoadDrawingTool.Tidier`）。`TidyKind? Kind`、`EditPreview Preview`、`RoadProfile Before`、`RoadProfile After`、`string WhyNot(TidyKind kind)`（使えれば空）、`Begin(TidyKind kind)`、`Refresh()`、`Decide()`、`Cancel()`
- 出す: `RoadDrawingSettings` に `SlopePlan Slope`、`CopyPlan Copy`、`CopyGapFor(RoadType, RoadType)`。間隔の自動は、向かい合う側の幅の合計に2 mを足す
- 出す: `DrawingText` に、新しい `EditError` の文

見本を見ている間、`RoadDrawingTool.Refresh` は見本を作り直すだけにし、引くときの仮の表示、吸い付き、つかめる所の案内を出さない。見本をやめる場所は `StopDragging` と同じにそろえ、`Selection.Prune` で選んだものが変わったときもやめる。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 道路を選んで Begin(Slope) → 仮の道路が1つ見え、道路網はJSONで同じ。Decide → 変わる。Undo 1回 → 元に戻る
// Begin のあとに設定を変えて Refresh → 見本が変わり、仮の道路は1つのまま
// Esc、Cancel → 道路網は同じ、仮の表示なし、選んだものは同じ。Enter → Decide と同じ
// 見本の途中で: Undo、道具の切り替え、オブジェクトの選択の変更、道路網の削除、新しい版 → 仮の表示が残らず、例外もない
// 見本の途中で MouseMove → 見本のまま。左を押す → 見本が消え、そのまま普段の動きになる
// WhyNot: 何も選ばない、離れた2本、枝道の付け根を2つ → それぞれ空でない文。使えるときは空
// 4つの Kind それぞれ → Decide で道路網が変わり、できた形が見本と同じ
// 断られる設定（Gap 0）→ 理由の文が出て、Decide しても変わらない
// 欄: 選んでいないと見えない。ボタンの有効と無効が WhyNot と合う。数字を変えると見本が変わる
// 2本の道路を選んで Copy、向きが逆の道路が混ざる → 同じ側にできる
```

- [x] **手順2: 失敗を確かめる** Unityのテスト → `RoadTidier` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` とUnityのテスト → 失敗0。1 km、角10個の道路で、見本の作り直しが50 ms以内
- [x] **手順5: コミット** `まとめて整える操作を、見本を見て決められるようにする`

---

### Task 8: 右クリックのメニュー、勾配のグラフ、印（Unity）

**ファイル:**

- 作成: `Pkg/Editor/Tidying/GradeGraph.cs`（`VisualElement`）
- 変更: `Editor/Editing/RoadMenu.cs`、`EditingGuides.cs`、`TidyPanel.cs`、`DrawingText.cs`、`UnityProject/Assets/Tools/Editor/ScenePhotographer.cs`
- テスト: `RoadMenuTests.cs`、`EditingGuidesTests.cs`、`RoadTidyTests.cs`

**受け渡し:**

- 使う: `Split`、`Join`、`CanJoin`、`RoadProfile`
- 出す: メニューの「ここで分ける」（`Line` と `Curve`）、「1本につなぐ」（`End`）
- 出す: `GradeGraph.Show(RoadProfile before, RoadProfile after)`。どちらも null でよい
- 出す: `static string DrawingText.GradeChange(RoadProfile before, RoadProfile after)`。例は `いちばん急な勾配 8.2 % → 5.2 %`。前がなければ後だけ

- [x] **手順1: 失敗するテストを書く**

```csharp
// まっすぐな所で「ここで分ける」→ 道路2本、分けた端が選ばれている。Undo 1回 → 1本
// カーブの上でも出る。制御点で直したカーブの上では出ない。端のすぐ横（0.4 m）→ 理由の文が出て、変わらない
// 分けた端で「1本につなぐ」→ 1本。種類の違う2本の端 → 灰色
// GradeChange: 前後の文、前がない、下り坂（絶対値で書く）
// Repaint: 見本の途中、高さの点がある道路を選んだとき → エラーなし。グラフに null、平らな道路、長さ0 → 例外なし
```

- [x] **手順2: 失敗を確かめる** Unityのテスト → 「ここで分ける」が見つからない
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** Unityのテスト → 失敗0
- [x] **手順5: 写真で確かめる** `ScenePhotographer` に `10-tidying.png`（両端をなだらかにした坂、カーブでつないだ2本、平行なコピー）を足す。欄、グラフ、ひし形の印は、編集画面の写真を一時的なコードで撮って見る（やり方は `progress.md`）。そのコードはコミットしない。**道具の欄が縦に伸びすぎて、道路を隠していないかも見る**
- [x] **手順6: コミット** `分ける・つなぐのメニューと、勾配のグラフを追加`

---

### Task 9: 仕上げ

**ファイル:** `docs/claude/progress.md`、`CLAUDE.md`、`docs/claude/specs/2026-12-24-hand-drawn-road-design.md`

- [x] **手順1: 全部を確かめる** `dotnet test`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [x] **手順2: 資料を直す** `progress.md` に、高さの点の決まりとCoreの使い方を書く。設計書の「高さ」に高さの点を、「まとめて整える機能」に操作の決まりを写す。`CLAUDE.md` は100行以内に収める
- [x] **手順3: コミット** `まとめて整える道具の資料を更新`
- [x] **手順4: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [x] **手順5: PRを作る** ユーザーに、次の6つの確認を頼む

  1. 右クリックで道路を分けて、つなぎ直せること。分けたときに形が変わって見えないこと。
  2. 坂の4つの形が、思ったとおりになること。自動の「なだらかにする長さ」がちょうどよいこと。
  3. 区間の選び方（点2つ、または道路）が分かりやすいこと。
  4. 2つの端をつないだカーブが自然なこと。
  5. 平行なコピーの間隔と左右が、思ったとおりになること。
  6. 見本、決める、やめるの流れと、グラフが見やすいこと。
