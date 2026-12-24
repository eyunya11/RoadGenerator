# 道路の形の計算（Core） 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 点と角と種類を渡すと、白線、縁石、歩道の付いた道路のメッシュと警告が返る計算部分を、Unityなしで動く形で作る。

**仕組み:** 保存するデータ（`RoadNetwork`）から、上から見た形（`PlanCurve`）と高さ（`HeightProfile`）を求める。種類の断面を帯の並び（`SectionLayout`）に直し、形に沿って並べてメッシュにする。編集は `RoadNetworkEditor` だけが行い、つながりを守る。

**使うもの:** .NET Standard 2.1、C# 9.0、NUnit、`dotnet test`

**設計書:** [2026-12-24-hand-drawn-road-design.md](../specs/2026-12-24-hand-drawn-road-design.md)。この計画は「作る順番」の1つ目だけを扱う。

**あとの計画に回すもの:** つかんで動かした端を別の道路につなぐ操作は「引く道具」、道路を分ける操作は「まとめて整える道具」、道路に置く物のデータは「種類を作る画面」で足す。

## 全体の制約

- Coreは .NET Standard 2.1 と C# 9.0。NuGetパッケージと `UnityEngine` を使わない。`record` と `init` は、Unityでコンパイルできないので使わない。
- 名前空間は `RoadGenerator.Core`。1ファイル1型、ファイル名は型名と同じ。型・メソッド・プロパティと公開フィールドはPascalCase、privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/Runtime/Core/`（以下 `Core/`）と `tests/RoadGenerator.Core.Tests/`（以下 `Tests/`）。
- 長さはメートル、角度はラジアン、座標は `double`。Yが上の左手系。進む向きに対して左を正とする。
- 保存する型は `[Serializable]` を付け、公開フィールドだけで作る。使ってよいのは、数値、文字列、`bool`、`enum`、`List<T>`、同じ決まりの型。`null` を許す数値と辞書は、Unityで保存できないので使わない。
- 試作の `.superpowers/prototype/core.js` は考え方の参考にするだけで、コードは写さない。
- 同じ入力からは同じ結果を返す。乱数、時刻、辞書の並び順に頼らない。
- ブランチは `feature/hand-drawn-road`。git worktreeは使わない。コミットメッセージは日本語。
- コマンドは、リポジトリのルートでGit Bashから実行する。
- `.meta` はUnityでしか作れないので、最後のタスクでまとめて作り、コミットする。

## 見落としやすい点

どれも、担当するタスクの手順にテストを入れてある。

1. 原点から遠い場所（10万 m先）に引いた道路: 形が崩れず、1 mm以内の正確さを保つ（タスク6）。
2. 短い角が続く道路: 計算できない数にならず、裏返った面もできない（タスク2、6）。
3. 枝道が互いに付き合う、または輪になる道路: 編集が終わらなくなることがない（タスク8）。
4. 道路の端を越える「場所ごとの変更」の範囲: 道路の長さに収めて使う（タスク7）。
5. 折り返す角と、同じ場所に重なった点: 例外を出さずに作るか、理由を返して断る（タスク2、8）。

---

### Task 1: 座標と基準の値

**ファイル:**

- 作成: `Core/Geometry/Vec2.cs`、`Core/Geometry/Vec3.cs`、`Core/Standards/DesignStandard.cs`
- 作成: `Tests/Vec2Tests.cs`、`Tests/DesignStandardTests.cs`
- 変更: `Packages/com.eyunya11.roadgenerator/Tests/Editor/CoreReferenceTests.cs`（`typeof(Vec3).Assembly.GetName().Name` を調べる形にする）
- 削除: `Core/CoreProbe.cs` と `.meta`、`Tests/CoreProbeTests.cs`（最初の機能を作るときに消す、と書いてある仮の型）

**受け渡し:**

- 出す: `readonly struct Vec2(double x, double z)`。`X`、`Z`、`Length`、`Normalized()`、`Left()`、`Rotate(double angle)`、`static Dot`、`static Cross`、`+ - *`
- 出す: `[Serializable] struct Vec3`。公開フィールド `X`、`Y`、`Z` と、コンストラクタ、`Vec2 Plan`、`bool IsFinite`
- 出す: `sealed class DesignStandard`。`static DesignStandard For(int speed)`、`static bool IsSupported(int speed)`、`int Speed`、`double MinRadius`、`double MaxGrade`、`double MinVerticalLength`、`double CrestRadius`、`double SagRadius`

- [x] **手順1: 失敗するテストを書く**

```csharp
// Vec2Tests: 左は、+Z を向いたときの -X
Assert.That(new Vec2(0, 1).Left().X, Is.EqualTo(-1).Within(1e-12));
Assert.That(Vec2.Cross(new Vec2(1, 0), new Vec2(0, 1)), Is.EqualTo(1));   // 正なら左へ曲がる

// DesignStandardTests
[TestCase(60, 150, 0.05, 50, 1400, 1000)]
[TestCase(50, 100, 0.06, 40, 800, 700)]
[TestCase(40, 60, 0.07, 35, 450, 450)]
[TestCase(30, 30, 0.08, 25, 250, 250)]
[TestCase(20, 15, 0.09, 20, 100, 100)]
// 引数は 速度, MinRadius, MaxGrade, MinVerticalLength, CrestRadius, SagRadius
// For(45) は ArgumentOutOfRangeException
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 3つの型を書き、仮の型を消す**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `座標と設計速度ごとの基準の値を追加`

---

### Task 2: 上から見た形（直線と円弧）

**ファイル:**

- 作成: `Core/Network/RoadCorner.cs`、`Core/Network/CornerMode.cs`
- 作成: `Core/Shape/PlanSolver.cs`、`PlanCurve.cs`、`PlanSegment.cs`、`LineSegment.cs`、`ArcSegment.cs`、`PlanPoint.cs`、`PlanNearest.cs`、`SolvedCorner.cs`、`CornerIssue.cs`、`LegSharing.cs`（すべて `Core/Shape/`）
- テスト: `Tests/PlanSolverTests.cs`、`Tests/PlanCurveTests.cs`

**受け渡し:**

- 使う: `Vec2`、`Vec3`
- 出す: `enum CornerMode { Largest, Fixed, Free }`
- 出す: `[Serializable] class RoadCorner`。`Vec3 Position`、`CornerMode Mode`、`double Radius`、`CornerMode ModeBeforeFree`、`double StartLength`、`double StartHandle`、`double EndHandle`、`double EndLength`（最後の4つはタスク3で使う。角からの距離）
- 出す: `static PlanCurve PlanSolver.Solve(Vec2 start, IReadOnlyList<RoadCorner> corners, Vec2 end, double leftWidth, double rightWidth)`
- 出す: `sealed class PlanCurve`。`double Length`、`IReadOnlyList<PlanSegment> Segments`、`IReadOnlyList<SolvedCorner> Corners`、`PlanPoint PointAt(double distance)`、`PlanNearest Nearest(Vec2 position)`
- 出す: `readonly struct PlanPoint`。`Vec2 Position`、`Vec2 Direction`、`double Curvature`（左へ曲がるとき正）、`Vec2 Offset(double left)`
- 出す: `readonly struct PlanNearest`。`double Distance`（道路に沿った距離）、`Vec2 Position`、`double Gap`
- 出す: `sealed class SolvedCorner`。`int Index`、`double Turn`、`double Radius`、`double LargestRadius`、`double StartDistance`、`double MiddleDistance`、`double EndDistance`、`CornerIssue Issue`
- 出す: `enum CornerIssue { None, Widened, Shortened, Pinched }`

**決まり:**

- 曲がる角度が0.5度未満なら、曲線を入れない。`StartDistance`、`MiddleDistance`、`EndDistance` は同じ値、`Radius` は `double.PositiveInfinity`。
- 半径の下限は、曲がる側の幅（左へ曲がるなら `leftWidth`）＋0.5 m。
- 隣り合う角の直線の分け方は、`LegSharing` に置く。両方の希望が入るなら希望どおり、両方 `Largest` なら半分ずつ。片方だけ `Largest` なら、もう片方の希望を先に入れ、`Largest` の側にも直線の4分の1は残す。両方 `Fixed` で入らないなら、半分以下で足りる側を希望どおりにし、残りをもう片方へ渡す。どちらも半分を超えるなら半分ずつ。
- 分けたあと、角の並び順に、隣が使い残した長さを足す。
- 曲がる角度は178度までとして計算する。0.01 m未満の間隔で並ぶ点は、1つとして扱う。
- 形の `Issue` は、`Pinched`（下限まで広げられない）、`Widened`（下限まで広げた）、`Shortened`（希望より縮めた）の順に優先する。

- [x] **手順1: 失敗するテストを書く**（幅は、書いていなければ左右とも2 m。座標は (X, Z)。許す差は1e-6）

```csharp
// まっすぐ: (0,0)→(100,0)            Length 100、PointAt(40).Position = (40,0)
// 直角_最大: (0,0),(50,0),(50,50)     Radius 50、Length 78.539816、Turn +π/2
// 直角_固定15:                       Radius 15、StartDistance 35、MiddleDistance 46.780972、EndDistance 58.561945、Length 93.561945
// 分け合い_最大どうし: (0,0),(40,0),(40,60),(100,60)          Radius 30, 30
// 分け合い_片方だけ固定10: 同じ点                               Radius 10, 50
// 使い残し: (0,0),(20,0),(20,60),(80,60) 最大どうし            Radius 20, 40
// 広げる: 直角、固定1、幅5.5                                   Radius 6、Widened
// 縮める: 直角、固定80                                         Radius 50、Shortened
// とがる: (0,0),(3,0),(3,3)、幅5.5                             Radius 3、Pinched
// 内側の幅を使う: 固定1、左2・右8  左へ曲がると2.5、右へ曲がると8.5
// ほぼ一直線の角: (0,0),(50,0),(100,0)                        Length 100、曲線なし
// 折り返し: (0,0),(50,0),(0,0) と、重なった点: (0,0),(50,0),(50,0),(50,50)
//     例外なし。Length と、0.5 mごとの PointAt がすべて有限の数
```

`PlanCurveTests` は、角が3つある道路で次を確かめる。

```csharp
// なめらか: 区切りの前後で、位置の差 1e-9 以下、向きの差 1e-9 以下
// 幅が一定: 0.5 mごとの点で、Nearest(PointAt(s).Offset(3)).Gap = 3（許す差 1e-6）
// 往復: Nearest(PointAt(s).Position).Distance = s（許す差 1e-6）
// 範囲の外: PointAt(-1) は始点、PointAt(Length + 1) は終点
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 書く** `PlanSegment` は `Length`、`PointAt`、`Nearest` を持つ抽象クラス。`Nearest` は、直線と円弧とも式で求める。
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `直線と円弧で道路の形を求める計算を追加`

---

### Task 3: 細かく直した角

**ファイル:**

- 作成: `Core/Shape/BezierSegment.cs`、`Core/Shape/FreeCorner.cs`
- 変更: `Core/Shape/PlanSolver.cs`、`Core/Shape/LegSharing.cs`、`Core/Shape/SolvedCorner.cs`
- テスト: `Tests/FreeCornerTests.cs`

**受け渡し:**

- 使う: タスク2の `PlanSolver.Solve`、`SolvedCorner`、`PlanSegment`
- 出す: `static void FreeCorner.Begin(RoadCorner corner, SolvedCorner solved)`（いまの円弧に近い4つの長さを入れ、`Mode` を `Free` にする）
- 出す: `static void FreeCorner.End(RoadCorner corner)`（`ModeBeforeFree` に戻す）
- 出す: `SolvedCorner` に `StartLength`、`StartHandle`、`EndHandle`、`EndLength`（縮めたあとの、実際に使った長さ）を足す。`RoadCorner` の値は書き換えない
- 出す: `SolvedCorner.Radius` は、`Free` のとき、いちばん急な所の半径

**決まり:**

- 4つの制御点は、角の前の直線上に2つ（`StartLength`、`StartHandle`）、後の直線上に2つ（`EndHandle`、`EndLength`）。`0 ≤ StartHandle ≤ StartLength`、`0 ≤ EndHandle ≤ EndLength` に収めて使う。
- 始めの値は、半径 `r`、曲がる角度 `θ` のとき、`StartLength = EndLength = r·tan(θ/2)`、`StartHandle = EndHandle = StartLength − (4/3)·tan(θ/4)·r`。
- 直線の分け合いでは `Fixed` と同じ扱いにするが、前と後で違う長さを希望できる。入りきらない側は、`Length` と `Handle` を同じ割合で縮め、`Shortened` にする。
- 半径が下限より小さくても広げず、`Pinched` にする。
- 曲線に沿った距離は、64区間の数値積分の表で当たりを付け、ニュートン法で合わせる。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 直角 (0,0),(50,0),(50,50) を固定30で解き、Begin する
// StartLength 30、StartHandle 13.431458（許す差 1e-6）
// 元の円弧とのずれ: 曲線上のどの点も、円の中心からの距離が30 ± 0.01
// Radius は 30 ± 3 %
// 直線とのつなぎ目で、向きの差 1e-9 以下
// StartLength 40・EndLength 20 にすると、EndDistance − StartDistance の区間の両端が、角から40 mと20 m
// 前の直線が20 mしかないとき: SolvedCorner の StartLength 20、StartHandle 8.954305、Shortened
// End で、Begin の前の Mode と Radius に戻る（Largest と Fixed の両方）
// 距離の正確さ: PointAt を0.1 mごとに取り、隣との間隔が 0.1 ± 0.0005
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `FreeCorner` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `制御点で細かく直すカーブを追加`

---

### Task 4: 高さ

**ファイル:**

- 作成: `Core/Shape/HeightProfile.cs`、`Core/Shape/ProfileSolver.cs`、`Core/Shape/RoadShape.cs`、`Core/Shape/RoadPoint.cs`
- テスト: `Tests/ProfileSolverTests.cs`

**受け渡し:**

- 使う: `PlanCurve`、`DesignStandard`、`LegSharing`
- 出す: `static HeightProfile ProfileSolver.Solve(PlanCurve plan, double startHeight, IReadOnlyList<RoadCorner> corners, double endHeight, DesignStandard standard)`
- 出す: `sealed class HeightProfile`。`double HeightAt(double distance)`、`double GradeAt(double distance)`、`double SteepestGrade`、`double SteepestDistance`、`IReadOnlyList<double> KeyDistances`（曲線の始まりと終わり）
- 出す: `sealed class RoadShape`。`PlanCurve Plan`、`HeightProfile Heights`、`double Length`、`RoadPoint PointAt(double distance)`
- 出す: `readonly struct RoadPoint`。`Vec3 Position`、`Vec2 Direction`、`double Curvature`、`double Grade`

**決まり:**

- 高さは、始点、角の `MiddleDistance`、終点で決まる。勾配は、上から見た距離に対する高さの比。
- 勾配の差を `Δ` とすると、放物線の長さは `max(MinVerticalLength, 半径 × |Δ|)`。半径は、山なりなら `CrestRadius`、くぼみなら `SagRadius`。`|Δ| < 1e-6` なら入れない。
- 入りきらないときは `LegSharing` で分け、前後の長さをそろえる。

- [x] **手順1: 失敗するテストを書く**（どれも一直線。許す差は1e-9）

```csharp
// 100 mで0→10 m、角なし: GradeAt(どこでも) 0.10、HeightAt(50) 5
// くぼみ: 高さ 0(0 m), 0(100 m), 5(200 m)、40 km/h → 長さ35
//     HeightAt(82.5) 0、HeightAt(100) 0.21875、HeightAt(117.5) 0.875
// 山なり: 高さ 0(0), 10(200), 0(400)、60 km/h → 長さ140  KeyDistances に130と270
//     HeightAt(200) 8.25
// 入りきらない: 高さ 0(0), 4(40), 0(80)、60 km/h → 0 mから80 mまでの放物線
// 勾配の続き方: 0.5 mごとに見て、隣との勾配の差が、0.5 / 100 以下（20 km/h、角2つ）
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路の高さと勾配の計算を追加`

---

### Task 5: 道路の種類、断面、白線

**ファイル:**

- 作成: `Core/Types/` に `RoadType.cs`、`RoadSection.cs`、`SectionBand.cs`、`BandKind.cs`、`LaneDirection.cs`、`LineStyle.cs`、`LineColor.cs`、`RoadForm.cs`、`IRoadTypeSource.cs`、`RoadTypeLibrary.cs`、`StandardRoadTypes.cs`
- 作成: `Core/Section/` に `SectionLayout.cs`、`SectionStrip.cs`、`SectionLine.cs`、`LineRole.cs`、`SurfaceKind.cs`
- テスト: `Tests/StandardRoadTypesTests.cs`、`Tests/SectionLayoutTests.cs`

**受け渡し:**

- 出す: `[Serializable] class RoadType`。`string Id`、`string Name`、`int DesignSpeed`、`RoadSection Ground`、`bool HasBridge`、`RoadSection Bridge`、`bool HasTunnel`、`RoadSection Tunnel`、`RoadSection SectionFor(RoadForm form)`（専用の断面がなければ `Ground`）
- 出す: `enum RoadForm { Auto, Ground, Bridge, Tunnel }`（この段階の `Auto` は `Ground`）
- 出す: `[Serializable] class RoadSection`。`List<SectionBand> Bands`（左から右）、`double KerbHeight = 0.15`、`double KerbWidth = 0.15`、`double SidewalkHeight = 0.05`
- 出す: `[Serializable] class SectionBand`。`BandKind Kind`、`double Width`、`LaneDirection Direction`、`LineStyle RightLine`、`LineColor RightLineColor`（右隣の帯との境目の線）
- 出す: `enum BandKind { Lane, Shoulder, Median, Sidewalk, Gutter }`、`LaneDirection { Forward, Backward, Both }`、`LineStyle { Auto, None, Solid, Dashed }`、`LineColor { White, Orange }`
- 出す: `static SectionLayout SectionLayout.Build(RoadSection section, bool crown)`。`double LeftWidth`、`double RightWidth`、`IReadOnlyList<SectionStrip> Strips`、`IReadOnlyList<SectionLine> Lines`
- 出す: `readonly struct SectionStrip`。`SurfaceKind Surface`、`double LeftOffset`、`double LeftHeight`、`double RightOffset`、`double RightHeight`（縦の面は左右の位置が同じ）
- 出す: `readonly struct SectionLine`。`LineRole Role { Center, Lane, Outer }`、`double Offset`、`LineStyle Style`、`LineColor Color`
- 出す: `enum SurfaceKind { Asphalt, WhiteLine, OrangeLine, Kerb, Sidewalk, Median, Gutter, Side }`
- 出す: `interface IRoadTypeSource { RoadType Find(string id); }`（ないときは `null`）、`RoadTypeLibrary : IRoadTypeSource`、`static IReadOnlyList<RoadType> StandardRoadTypes.All`、`static RoadType StandardRoadTypes.Missing`（幅4 mの1車線。`Id` は空文字列）

**決まり:**

- 5種類の `Id` は `city-avenue`、`city-two-lane`、`residential`、`rural-two-lane`、`rural-narrow`。名前、速度、帯は設計書の表のとおり。左側通行なので、左の車線が `Forward`。
- 位置0は、最初と最後の「車線・路肩・中央分離帯」の間の真ん中。側溝と歩道は数えない。
- `Auto` の線は、設計書の白線の決まりに従う。車道の幅は車線の幅の合計。`Both` の車線の隣には、中央線も境界線も引かない。
- 線の太さは0.15 m。線は境目を中心に置き、路面を切り分けて、同じ高さの `SectionStrip` にする。`Solid` と `Dashed` の色は `SurfaceKind` に反映する。
- `crown` が真なら、車道の高さは中央から外へ2 %下がる。中央分離帯があれば、その両端から外へ下がる。線がない車線が中央をまたぐときは、中央で分ける。
- 縁石は、歩道と中央分離帯が車線か路肩に接する側に、その帯の幅の中から取る。縁石の上面は、接する車道の端より `KerbHeight` 高く、歩道の面は `SidewalkHeight` 高い。中央分離帯の面は、縁石と同じ高さ。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 全幅: 22.5、11、4、7、3（LeftWidth + RightWidth）。左右対称なので LeftWidth = 全幅/2
// 片側だけの歩道: 左に3 mの歩道、路肩0.5、車線3×2、路肩0.5 → LeftWidth 6.5、RightWidth 3.5
// 片側だけの側溝0.5: 車道の位置は、側溝がないときと同じ
// 線の数（中央, 境界, 外側）: 大通り(0,2,2) 街(1,0,2) 住宅街(0,0,0) 田舎2車線(1,0,2) 細い道(0,0,0)
// 中央線: 車線2.7×2 はなし。2.75×2 は破線。3×4で分離帯なしは実線
// 線の位置: 街の外側線は ±3.0、中央線は0
// 上書き: 街の中央の境目を Solid・Orange にすると、その線だけ変わる。None なら消える
// 帯に隙間がない: 隣り合う Strip の右端と左端が、位置も高さも一致する（5種類、crown の真偽とも）
// 高さ（街、crown=true）: 位置0で0、縁石の車道側（3.5）で -0.07、縁石の上 0.08、歩道 -0.02
// 縁石の幅: 街の歩道側は、位置3.5〜3.65が Kerb、3.65〜5.5が Sidewalk
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路の種類5つと、断面と白線の計算を追加`

---

### Task 6: メッシュ

**ファイル:**

- 作成: `Core/Mesh/` に `RoadMeshBuilder.cs`、`RoadMesh.cs`、`RoadMeshChunk.cs`、`RoadMeshPart.cs`、`MeshQuality.cs`、`RoadSampler.cs`
- テスト: `Tests/RoadMeshBuilderTests.cs`、`Tests/RoadSamplerTests.cs`、`Tests/MeshAssert.cs`（面積、辺、向きを調べる補助）

**受け渡し:**

- 使う: `RoadShape`、`SectionLayout`、`RoadType`
- 出す: `static RoadMesh RoadMeshBuilder.Build(RoadShape shape, RoadType type, MeshQuality quality)`（タスク7で範囲の引数を足す）
- 出す: `sealed class RoadMesh`。`Vec3 Origin`（道路の始点）、`IReadOnlyList<RoadMeshChunk> Chunks`
- 出す: `sealed class RoadMeshChunk`。`double StartDistance`、`double EndDistance`、`IReadOnlyList<RoadMeshPart> Parts`
- 出す: `sealed class RoadMeshPart`。`SurfaceKind Surface`、`float[] Positions`、`float[] Normals`、`float[] Uvs`、`int[] Indices`（位置は `Origin` からの差。3つ、3つ、2つずつ並べる）
- 出す: `sealed class MeshQuality`。`double CurveError`、`bool Crown`、`bool KerbShape`、`bool Lines`、`bool DashedLines`、`double ChunkLength`、`static Realistic`、`static Simple`、`static Collision`、`MeshQuality AtLevel(int level)`
- 出す: `static double[] RoadSampler.Sample(RoadShape shape, double curveError, double leftWidth, double rightWidth, IReadOnlyList<double> required)`

**決まり:**

| 設定 | CurveError | Crown | KerbShape | Lines | DashedLines |
|---|---|---|---|---|---|
| `Realistic` | 0.02 | はい | はい | はい | はい |
| `Simple` | 0.05 | いいえ | はい | はい | はい |
| `Collision` | 0.05 | いいえ | はい | いいえ | いいえ |

- `ChunkLength` はどれも100。`AtLevel(0)` はそのまま、`AtLevel(1)` は `CurveError` を5倍、`AtLevel(2)` は25倍にして `KerbShape` と `DashedLines` を切る。
- `KerbShape` を切ると、縁石は歩道の面と同じ高さの歩道として作る。
- `CurveError` は、外側の端と弦との離れの上限。まっすぐで勾配が一定の所には、必要な位置のほかに点を足さない。
- 必要な位置は、区切り、カーブと放物線の始まりと終わり、破線の始まりと終わり。破線は、道路の始点から5 m塗って5 m空ける。空いた所は `Asphalt` になる。
- 1つの距離で、断面のすべての点を並べる。隣の帯と点がそろい、すき間ができない。
- 半径より内側へはみ出す点は、円の中心で止める。面積のない三角形は出さない。
- 外側の側面と両端の面は、`Side` として端の高さから0.3 m下まで作る。`Collision` にも付ける。
- 三角形は、表から見て時計回り。`(b−a)×(c−a)` が表を向く。UVは、横が位置、縦が距離（m）。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 面積は、上を向いた三角形の合計。Simple、まっすぐ100 m
// 細い道: Asphalt 300
// 田舎の2車線: WhiteLine 37.5（外側線30、中央線7.5）、上面の合計 700
// すき間なし: 縦の面も含めた全部の三角形で、1つだけが使う辺は、側面の下の端か、区切りの端にある（5種類、カーブと坂のある道路、Realistic）
// 向き: 上面の三角形の向きと法線が、すべて上向き。とがる角 (0,0),(3,0),(3,3) の街の2車線でも同じ
// 数値: すべて有限。Indices はすべて範囲内
// 区切り: 250 m → 0-100、100-200、200-250。境目の点の位置が、前後で一致
// 遠い場所: 始点 (100000.1, 0, 100000.1) の道路と、原点の道路で、Positions の差が 1e-3 以下
// 高さ: 街、Realistic で、縁石の上面の最大の高さが 0.08（許す差 1e-5）
// 円弧の細かさ: 半径50・幅2 mで、CurveError 0.02 のとき、弦との離れが0.02以下。0.5 にすると点が減る
// 粗さ: 三角形の数が AtLevel(0) > AtLevel(1) > AtLevel(2)（カーブのある街の2車線、300 m）
// Collision: WhiteLine と OrangeLine の部分がない
// 同じ結果: 2回作って、すべての配列が一致
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路のメッシュを作る計算を追加`

---

### Task 7: 場所ごとの変更

**ファイル:**

- 作成: `Core/Network/RoadRange.cs`、`RangeKind.cs`、`RoadSide.cs`、`Core/Section/SectionPlan.cs`
- 変更: `Core/Mesh/RoadMeshBuilder.cs`、`Core/Section/SectionLayout.cs`
- テスト: `Tests/RoadRangeTests.cs`

**受け渡し:**

- 出す: `[Serializable] class RoadRange`。`double Start`、`double End`、`RoadSide Side { Both, Left, Right }`、`RangeKind Kind { NoKerb, NoSidewalk, CenterLine, LaneLine, OuterLine, Form }`、`LineStyle Style`、`LineColor Color`、`RoadForm Form`
- 出す: `static RoadMesh RoadMeshBuilder.Build(RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality)`（タスク6の形は消し、呼ぶ所を直す）
- 出す: `SectionPlan`。距離ごとに、使う断面と縁石の高さを返す。`Build` の中だけで使うので `internal` にする

**決まり:**

- 範囲は0から道路の長さまでに収める。`Start ≥ End` になったものは無視する。
- 重なった範囲は、リストの後ろを使う。
- `NoSidewalk` は、その側の歩道と縁石をなくす。道路の端は車道の端になり、切れ目に `Side` の面を付ける。
- `NoKerb` は、範囲の内側の両端1 mずつで縁石を下げる。下げきった所では、縁石の幅の中で、車道の高さから歩道の高さまで斜めに上げ、`Sidewalk` にする。範囲が2 mより短いときは、真ん中で折り返す。
- 線の範囲は、種類の設定より優先する。`Side` は `OuterLine` だけで使う。
- 破線は、範囲の始まりからではなく、道路の始点から数える。

- [x] **手順1: 失敗するテストを書く**（街の2車線、まっすぐ100 m、`Simple`）

```csharp
// NoSidewalk 左 20–40: Kerb と Sidewalk の上面の合計 360（ないとき400）
// NoKerb 左 20–40: 縁石の車道側の上面の高さが、19 mで0.15、20.5 mで0.075、30 mで0
// NoKerb 左 20–21: 20.5 mで0.075
// CenterLine Solid・Orange 20–60: OrangeLine 6、WhiteLine は 30 + 4.5
//     （残る中央線の破線は、0–5、10–15、60–65、70–75、80–85、90–95 の30 m分）
// 重なり: Orange 20–60 のあとに None 40–80 を足すと、OrangeLine 3
// 端を越える範囲 -10–500 は、0–100と同じメッシュ。Start 50・End 50 は、範囲なしと同じメッシュ
// すき間なし: 上のすべてで、タスク6の「すき間なし」と「向き」が通る
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → `RoadRange` がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `縁石や線を場所ごとに変えられるようにする`

---

### Task 8: 道路網と、つながりを守る編集

**ファイル:**

- 作成: `Core/Network/` に `RoadNetwork.cs`、`RoadNode.cs`、`Road.cs`、`RoadShapeBuilder.cs`、`RoadNetworkEditor.cs`、`EditResult.cs`、`EditError.cs`、`RoadNetworkValidator.cs`、`NetworkProblem.cs`、`NetworkProblemKind.cs`
- テスト: `Tests/RoadNetworkEditorTests.cs`、`Tests/RoadNetworkValidatorTests.cs`

**受け渡し:**

- 使う: `PlanSolver`、`ProfileSolver`、`IRoadTypeSource`、`RoadRange`
- 出す: `[Serializable] class RoadNetwork`。`const int CurrentVersion = 1`、`int Version`、`int NextId = 1`、`List<RoadNode> Nodes`、`List<Road> Roads`、`RoadNode FindNode(int id)`、`Road FindRoad(int id)`、`RoadNetwork Clone()`
- 出す: `[Serializable] class RoadNode`。`int Id`、`Vec3 Position`、`int OnRoadId`（0ならなし）、`double OnRoadDistance`
- 出す: `[Serializable] class Road`。`int Id`、`int StartNodeId`、`int EndNodeId`、`string TypeId`、`List<RoadCorner> Corners`、`List<RoadRange> Ranges`、`bool HasCollider = true`
- 出す: `static RoadShape RoadShapeBuilder.Build(RoadNetwork network, Road road, IRoadTypeSource types)`
- 出す: `sealed class RoadNetworkEditor(RoadNetwork network, IRoadTypeSource types)`。どれも `EditResult` を返す
  - `AddRoad(string typeId, IReadOnlyList<Vec3> points)`
  - `RemoveRoad(int roadId)`、`SetType(int roadId, string typeId)`
  - `MoveNode(int nodeId, Vec3 position)`、`Detach(int nodeId, int roadId)`
  - `AddCorner(int roadId, int index, Vec3 position)`、`MoveCorner(int roadId, int index, Vec3 position)`、`RemoveCorner(int roadId, int index)`、`SetCorner(int roadId, int index, RoadCorner corner)`
- 出す: `sealed class EditResult`。`bool Success`、`EditError Error { None, NotFinite, TooShort, NotFound, UnknownType }`、`int RoadId`、`IReadOnlyList<int> ChangedRoadIds`（小さい順）
- 出す: `static IReadOnlyList<NetworkProblem> RoadNetworkValidator.Validate(RoadNetwork network, IRoadTypeSource types)`。`NetworkProblem` は `Kind { NewerVersion, MissingNode, MissingType, InvalidNumber }`、`int RoadId`、`int NodeId`

**決まり:**

- `AddRoad` の端は、0.01 m以内に端の点があればそれを共有する。なければ、0.01 m以内にある道路の途中に付ける。どちらもなければ新しい点を作る。
- 共有した点に集まる端が2本だけで、種類が同じ別々の道路なら、1本にまとめる。残すのは番号の小さい道路。継ぎ目は `Largest` の角にし、`Ranges` は、まとめたあとの距離と左右に直す。
- 道路の形が変わったら、付いている点を、元の位置からいちばん近い所へ移し、高さも合わせる。`Ranges` の両端も同じ。動いた点につながる道路も同じように直す。1回の編集で同じ道路を直すのは1度だけにする。
- 付いている点を `MoveNode` で動かすと、その道路から離れない範囲で、いちばん近い所へ移る。離すときは `Detach` を使う。
- `Detach` は、その道路の端だけを、同じ位置の新しい点に付け替える。
- 失敗したときは、`network` を何も変えない。長さは、点を順に結んだ合計が0.5 m未満なら `TooShort`。
- つかんで動かす画面は、つかむ前の `Clone()` から毎回やり直す。Coreは途中の状態を持たない。
- 種類が見つからない道路は、`StandardRoadTypes.Missing` で形を作る。`TypeId` は書き換えない。

- [x] **手順1: 失敗するテストを書く**

```csharp
// 同じ種類を続けて引く: (0,0)-(50,0) と (50,0)-(50,50) → 道路1本、角1つ、Largest、Length 78.539816
// 違う種類: 道路2本、同じ番号の点を共有。MoveNode で両方の端が動き、ChangedRoadIds に2本とも入る
// 同じ種類で3本目: 3本とも残り、点を共有する
// 枝道: 0–100 の道路の (40,0) から引く → 元の道路は1本のまま。OnRoadId は元の道路、OnRoadDistance 40
// 枝道の追従: 元の終点を (100,20) へ動かす → 点と元の道路の Gap が 1e-6 以下、高さも一致、枝道も ChangedRoadIds に入る
// 元の道路を消す: 枝道は残り、OnRoadId 0、位置は同じ
// 枝道の枝道: いちばん元を動かすと、3本とも ChangedRoadIds に入る
// 互いに付き合う2本と、端どうしをつないだ輪: MoveNode が1秒以内に終わる（[Timeout(1000)] ではなく、時間を測って確かめる）
// まとめたときの範囲: 逆向きに引いた道路の Left 10–20（長さ50）が、まとめたあと Right になり、同じ場所を指す
// 断る: NaN → NotFinite、0.3 m → TooShort、知らない種類で AddRoad → UnknownType。どれも network は前と同じ
// 重なった点: (0,0),(50,0),(50,0),(50,50) は成功し、角は1つ
// Clone を変えても、元は変わらない
// 保存と読み込み: System.Text.Json（IncludeFields = true）で往復し、同じメッシュになる
// Validate: Version 2 → NewerVersion。ない種類 → MissingType で、TypeId は残り、幅4 mの形ができる
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめる** `dotnet test` → 失敗0
- [x] **手順5: コミット** `道路網のデータと、つながりを守る編集を追加`

---

### Task 9: 警告、速さ、Unityでの確認

**ファイル:**

- 作成: `Core/Checks/RoadChecker.cs`、`RoadWarning.cs`、`RoadWarningKind.cs`
- 作成: Unityが作る `.meta`（`Core/` の新しいフォルダとファイルすべて）
- 変更: `docs/claude/progress.md`、`CLAUDE.md`（作業進捗の節）
- テスト: `Tests/RoadCheckerTests.cs`、`Tests/RoadMeshSpeedTests.cs`

**受け渡し:**

- 使う: `RoadShape`、`RoadType`、`DesignStandard`、`SolvedCorner`
- 出す: `static IReadOnlyList<RoadWarning> RoadChecker.Check(RoadShape shape, RoadType type)`（距離の小さい順）
- 出す: `readonly struct RoadWarning`。`RoadWarningKind Kind { SmallRadius, SteepGrade, Widened, Shortened, Pinched }`、`double Distance`、`double Value`、`double Limit`

- [x] **手順1: 失敗するテストを書く**

```csharp
// 街の2車線（40 km/h）、直角、半径30 → SmallRadius、Value 30、Limit 60、Distance は角の MiddleDistance
// 同じ角を半径60（直線は100 mずつ） → 警告なし
// 住宅街（20 km/h）、100 mで10 m上がる → SteepGrade、Value 0.10、Limit 0.09。9 mなら警告なし（比べるときは1e-6の差を許す）
// 広げた角は Widened と SmallRadius、とがった角は Pinched と SmallRadius の両方を返す
// 速さ: 1 km、角10個、街の2車線、Realistic。1回慣らしてから5回測った中央の値を TestContext に書く。500 ms未満
```

- [x] **手順2: 失敗を確かめる** `dotnet test` → 型がないというコンパイルエラー
- [x] **手順3: 書く**
- [x] **手順4: 成功を確かめ、速さを読む** `dotnet test -c Release --logger "console;verbosity=detailed"` → 失敗0。速さの値を `progress.md` に書く。設計書の目標は50 ms。超えたら、いちばん時間のかかる所を直してから進む。500 msは、遅いCIでも落ちないようにした上限
- [x] **手順5: コミット** `基準から外れた所を知らせる警告を追加`
- [x] **手順6: Unityで開いて `.meta` を作り、テストする** `UnityProject` をエディタで開いていないことを確かめ、CLAUDE.mdのEditModeのコマンドを実行する。`UnityProject/Logs/test-results.xml` で失敗0、`test.log` に `error CS` がないこと
- [x] **手順7: `.meta` の過不足を調べる** `bash tools/check-meta.sh` → 出力なし、終了コード0
- [x] **手順8: 進捗を更新し、コミット** `道路の形の計算の.metaと進捗を追加`

---

## 仕上げ

全体のレビューのあと、`feature/hand-drawn-road` からPRを作る。マージはユーザーが行う。PRには、この段階ではUnityの画面に道路が出ないことと、確かめた内容を書く。
