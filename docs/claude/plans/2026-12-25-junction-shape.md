# 交差点のでき方と形 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 道路を交わらせると交差点の形が自動ででき、道路を動かせば付いてくるようにする。

**仕組み:** 道路は切らずに、`RoadCrossing`（十字の交わり）を記録する。交差点は、交わりと道路の端から毎回計算する。道路のメッシュを口で切り、間を交差点のメッシュでふさぐ。

**使うもの:** Unity 6000.3.16f1、Unity Test Framework、C# 9.0、NUnit

**設計書:** [2026-12-25-intersections-design.md](../specs/2026-12-25-intersections-design.md)。この計画は「作る順番」の1つ目を扱う。

**ここで作らないもの:**

- 交差点の中の線、横断歩道、停止線、止まれ（2つ目のPR）。この計画では、口の位置を角だけから決める。停止線まで口を延ばすのは2つ目。まとまる範囲もそのとき広がる。
- `JunctionEdit` と `RoadCrosswalk`。使う操作がまだないので、2つ目で足す。主の入れ替え、角の長さの変更、手でまとめる操作もない。
- 交差点をクリックして選ぶ操作（5つ目）。今までどおり、交差点の中のクリックで枝道を引き始められる。
- 種類の違う2本の端のつなぎ目（6つ目）。

## 全体の制約

- 名前空間は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型。privateフィールドは `_camelCase`。
- 置き場所は `Packages/com.eyunya11.roadgenerator/`（以下 `Pkg/`、Coreは `Core/` と書く）。新しいCoreの型は `Core/Junctions/` に置き、保存するデータだけ `Core/Network/` に置く。Coreのテストは `tests/RoadGenerator.Core.Tests/`、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- 長さはメートル、角度はラジアン、座標は倍精度。左右は始点から終点を見た向き。
- 画面の文は日本語。メニューの名前は `DrawingText.InMenu` を通す。
- 同じ入力からは同じ結果を出す。番号の順に処理し、`Dictionary` の並び順に頼らない。
- ブランチは `feature/intersections`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドで実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら閉じてもらい、勝手に終了させない。** 以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityで一度開いてできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。
- `UnityProject/ProjectSettings/URPProjectSettings.asset` はコミットに入れない。

## 先に試して分かったこと

捨てる試作で、角と中の面を確かめた。3〜5本の端が集まる点4000通りと、2本が交わる所4000通り（角度は30度以上、種類は標準の5つ）で、すき間も面の重なりも出なかった。

- 縁どうしの交点をたどって外周を求める方法は、広い道路の端と狭い道路の端が集まる所で崩れた。**点のまわりの向きの順に隣の道路を選び、その2本の縁だけを調べる**と崩れない。
- 中の面は、主の道路の車道を通し、残りを左右の多角形に分けてふさぐ。端が集まる点の約2割では、この分け方が合わない。そのときは全体を1つの面としてふさぐと、必ずふさがった。
- 広い道路と狭い道路の端が集まると、口が点より内側に来ることがある。点から0.5 m以上離す。
- 交差点1つの計算は1 msに届かない。
- 近い2つの交差点（間8〜30 m）も、同じ方法で1つにまとまった。崩れたのは、平行な2本の歩道どうしが重なるときだけ。

## 主な決まり

| 項目 | 決まり |
|---|---|
| 主の道路 | 車道の広いほう。差が1 cm以内なら、番号の小さいほう。枝道の付け根で同じ広さなら、通り抜けるほう |
| 切り取る長さ `c` | 級の組で決まる。1-1は12、1-2と2-2は10、3級が入れば5、4級が入れば3 |
| 道路の級 | 4車線以上は1級。中央線か中央分離帯があり、40 km/h以上は2級、未満は3級。それ以外は4級 |
| 角の始まり | 車道の縁どうしの交点から、道路aに沿って `c / (2 sin(θ/2)) + (wb + wa cosθ) / sinθ`。`θ` は2本の間の角度、`wa` と `wb` は縁石を含む歩道の幅。歩道が片方だけなら、両方にその幅を使う。どちらにもなければ0 |
| 縁石の曲がり | 角の始まりと終わりで直線に接する3次の曲線。制御点までの長さは `D / (3 cos²(φ/4))` と、角の長さの9割の、短いほう。`D` は両端の距離、`φ` は曲がる角度 |
| 角にしない所 | 間の角度が165度以上か、縁が交わらないとき。3 mかけて（幅が違えば、差の1.5倍かけて）なめらかにつなぐ。195度を超えたら、点の位置でつなぐ |
| 口の位置 | その道路の左右の角のうち、遠いほう。点から0.5 m以上 |
| 中央分離帯 | 中央線のある道路が2本以上で、どれかに歩道があれば、交差点の中では切る。それ以外では、主の道路の分離帯を通す |

道路を調べる長さは、点から100 mまでとする。

## 見落としやすい点

テストに入れる場所を、かっこに書いた。

- 前からあった重なりのある道路を、少し動かしたとき。重なりのまま残り、勝手に交差点にならない（Task 2）。
- 交差点の真上で道路を分けたとき、まとめ直したとき。交差点が二重にも、なくなりもしない（Task 2）。
- 自分自身と交わる道路と、輪になった3本の高さ。止まらずに計算が終わる（Task 3）。
- 交差点のすぐそばで終わる短い道路。口にせず中に入れ、道路のメッシュに切れ端を残さない（Task 4）。
- 枝道のある道路を含む、前の版のシーン。開いただけでデータは変わらず、形だけが交差点になる（Task 8）。

---

### Task 1: 交わりのデータ

**ファイル:**

- 作成: `Core/Network/RoadCrossing.cs`、`Core/Network/CrossingKind.cs`
- 変更: `Core/Network/RoadNetwork.cs`、`RoadNetworkEditor.cs`（`NextId`、`RemoveRoad`、版）、`RoadNetworkDiff.cs`、`RoadNetworkValidator.cs`、`NetworkProblem.cs`、`NetworkProblemKind.cs`、`Pkg/Runtime/Unity/ProblemText.cs`
- テスト: `RoadCrossingDataTests.cs`、`RoadNetworkDiffTests.cs`、`RoadNetworkValidatorTests.cs`

**受け渡し（出す）:**

```csharp
[Serializable] public class RoadCrossing
{
    public int Id;
    public int FirstRoadId;  public double FirstDistance;
    public int SecondRoadId; public double SecondDistance;
    public Vec3 Position;        // Yは、主の道路に合わせる高さ
    public CrossingKind Kind;
    public bool IsIgnored;       // 「交差点にしない」
    public bool IsJunction { get; }  // Kind が Junction で、IsIgnored でない
    public bool Uses(int roadId);
    public double DistanceOn(int roadId, bool isFirst);
    public RoadCrossing Clone();
}
public enum CrossingKind { Junction, Separate, TooSharp }   // 交差点、立体交差、角度が小さすぎる
// RoadNetwork: List<RoadCrossing> Crossings、FindCrossing(int id)、CurrentVersion = 4、internal const int CrossingsVersion = 4
// NetworkProblemKind: MissingCrossingRoad（相手の道路がない）、CrossingOffRoad（距離が道路の外）
```

設計書の「合わせる高さ」は `Position.Y` に入れる。場所も一緒に持つと、道路が動いたあとに「前の場所にいちばん近い交点」を探せる。`Kind` は、編集のたびに決め直して書き込む。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// Clone → 写しの交わりを変えても、元は変わらない
// 番号7の交わりだけがある道路網で編集を始める → 次の番号は8以上
// 道路を消す → その道路の交わりも消える。ほかの交わりは残る
// 交わりを1つ足した編集のあと → Version は4。交わりのない編集では上がらない
// Diff: 交わりの距離、場所、種類、印のどれか1つが違う → 2本とも変わった道路に入る
// Validate: 相手の道路がない → MissingCrossingRoad。距離が -1、長さ+1 → CrossingOffRoad。NaN → InvalidNumber
//           点と同じ番号 → DuplicateId。どれも、データは消えない
// 版3のデータ（Crossings なし）を読む → 空のリスト。版5 → NewerVersion
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → `RoadCrossing` がないというコンパイルエラー
- [ ] **手順3: 書く** `ProblemText` には「交わりの相手の道路がありません」「交わりの場所が道路の外にあります」を足す
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `道路の交わりを保存できるように`

---

### Task 2: 交わりを見つけ、道路と一緒に動かす

**ファイル:**

- 作成: `Core/Junctions/RoadMeeting.cs`、`MeetingFinder.cs`、`CrossingUpdater.cs`、`RoadOverlap.cs`、`OverlapFinder.cs`
- 変更: `Core/Network/RoadNetworkEditor.cs`（`Done`、`Split`、`MergeAt`、`Reverse`）
- テスト: `MeetingFinderTests.cs`、`RoadCrossingTests.cs`

**受け渡し（出す）:**

```csharp
public readonly struct RoadMeeting { double FirstDistance, SecondDistance; Vec2 Position; double Angle; }  // Angle は0〜π/2
internal static class MeetingFinder
{
    static IReadOnlyList<RoadMeeting> Find(RoadIndex index, int firstRoadId, int secondRoadId);  // 同じ番号なら自分自身との交わり
}
public sealed class RoadOverlap { int FirstRoadId; int SecondRoadId; RoadMeeting Meeting; }
public static class OverlapFinder { static IReadOnlyList<RoadOverlap> Find(RoadIndex index, IEnumerable<int> roadIds); }
// RoadNetworkEditor
public EditResult SetCrossingIgnored(int crossingId, bool isIgnored);  // なければ NotFound
public EditResult AddCrossings(IEnumerable<int> roadIds);              // 前からの重なりを交わりにする。なければ NotFound
```

**進め方:**

- 中心線の折れ線（`RoadIndex.Samples`）で交点を探し、`PlanCurve.Nearest` を交互に使って1 mm以内まで寄せる。道路の組は `Near` でしぼる。
- 片方の端がもう一方に付いている所と、端を共有する所は、交点に数えない。
- 編集の前の写し（`_before`）をエディタが持ち、`Done` で比べる。変わった道路の交点を、次の順に割り当てる。
  1. 記録のある交わりに、近い順で1つずつ。割り当てのない交わりは消す。
  2. 編集の前からあった、記録のない重なりに。1 cm以内なら道路の番号が違っても同じとみなす。それ以外は、同じ組の中で近い順。
  3. 残りは新しい交わりとして足す。
- `Kind` は、角度が15度より小さければ `TooSharp`、交わりの高さ合わせをする前の高さの差が1 m以上なら `Separate`、それ以外は `Junction`。
- `Split` は、切る所より先の交わりを新しい道路に付け替える。切る所が交わりから0.5 m以内なら、交わりを消し、新しい端を相手の道路に付ける。`MergeAt` は、なくなる道路の番号を残る道路に替える。距離は、どれも割り当ての段階で計算し直す。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// MeetingFinder: (0,-50)-(0,50) と (-50,0)-(50,0) → 1つ。距離は50と50、角度90度。60度の交差 → 角度60度
//   S字と直線 → 3つ。平行、離れた道路 → 0。8の字の道路 → 自分自身と1つ。端が付いた枝道、端を共有する2本 → 0
// 引く: 交わる2本 → 交わり1つ、Kind は Junction。3本を貫く1本 → 3つ。枝道として付けた端 → 0
// 高さ: 差0.99 → Junction、1.00 → Separate。あとから1.5 m持ち上げる → Separate。戻す → Junction。番号は同じ
// 角度: 14度 → TooSharp、16度 → Junction
// 動かす: 交わる道路を横へ20 m → 番号は同じで、距離だけが変わる。交わらない所まで → 消える
//   2回交わる道路の片方の交わりがなくなる → 残るのは、近いほうの番号
// 前からの重なり（Crossings を空にしたデータ）: 片方を1 m動かす → 増えない。さらに別の道路と交わらせる → その分だけ増える
//   OverlapFinder → 重なり1つ。AddCrossings → 交わり1つ、重なり0。もう一度 → NotFound
// 分ける: 交わりの10 m手前 → 交わりは新しい道路へ移る。交わりの真上 → 交わり0、2つの端が相手の道路に付く
//   まとめ直す → 交わりが1つに戻る
// 向きを変える → 距離が「長さ − 前の距離」になる。番号は同じ
// SetCrossingIgnored(true) → 道路を動かしても印が残る。断られた編集 → 交わりは変わらない
// 平行なコピーが別の道路と交わる → 写した道路にも交わりができる
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0。前からあるテストで交わる道路を使うものは、期待する値が変わる理由を1つずつ確かめてから直す
- [ ] **手順5: コミット** `道路が交わった所を見つけ、動かしても付いてくるように`

---

### Task 3: 高さを合わせる

**ファイル:**

- 作成: `Core/Junctions/CrossingHeights.cs`、`Core/Junctions/MainRoad.cs`
- 変更: `Core/Network/RoadShapeBuilder.cs`、`Core/Shape/ProfileSolver.cs`、`Core/Junctions/CrossingUpdater.cs`
- テスト: `CrossingHeightTests.cs`

**受け渡し（出す）:**

```csharp
internal static class MainRoad { static bool IsFirstMain(RoadNetwork network, RoadCrossing crossing, IRoadTypeSource types); }
// 自分自身と交わる道路では、距離の小さいほうが主
internal static class CrossingHeights
{
    // points: 端、角、高さの点（距離の順）。合わせる側になる交わりごとに、平らな所と坂を足す
    static void AddTo(List<(double Distance, double Height)> points, RoadNetwork network, Road road, IRoadTypeSource types, PlanCurve plan);
}
```

**進め方:**

- 交わりの前後に、主の車道の半分の幅（斜めなら `sin` で割る）だけ平らな所を作り、`Position.Y` に合わせる。その外側は、高さの差を2.5 %で割った長さで元の高さへ戻す。角、端、高さの点、隣の交わりが先にあれば、そこまでで戻す。平らな所がないと、縦の丸めで交わりの高さがずれる。
- `RoadShapeBuilder.Build` の中で足すので、表示、つかむ操作、警告のすべてが同じ高さを使う。`Kind` を決めるときだけ、足さない形を作る。
- `CrossingUpdater` は「主の高さを書き込む → 変わった道路に付いた枝道を `RoadPropagation` で動かす」を、変化が0.1 mm以下になるまで、8回まで繰り返す。高さが変わった道路も `ChangedRoadIds` に入れる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 高さ0の大通りと、高さ0.8の2車線 → 交わりで2車線は0.000（誤差1 mm）、大通りの高さは全体で変わらない
//   2車線の40 m先は0.8のまま。途中の勾配は2.6 %以下。交差点にしない → 元の高さに戻る
// 同じ幅: 先に引いたほうが主。あとから広い道路を引く → 狭いほうの高さが変わり、ChangedRoadIds に入る
// 交わりの20 m先に角（高さ0.8）→ 角の高さは0.8のまま。端が10 m先 → 端の高さは変わらない
// 上り5 %の主 → もう一方は、交わりの所の主の高さで平らになる
// 高さを合わせた道路に付いた枝道 → 端の高さが道路と一致（誤差1 mm）
// A×B、B×C、C×A の輪（高さ0、0.4、0.8）、8の字の道路 → 計算が終わり、2回続けて直しても結果が同じ
// 差1.2 mの立体交差 → どちらの高さも変わらない
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo --filter CrossingHeight` → 高さが0.8のままで失敗
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `交わる道路の高さを、主の道路に合わせるように`

---

### Task 4: 交差点の範囲と角を求める

**ファイル:**

- 作成（`Core/Junctions/`）: `Junction.cs`、`JunctionMouth.cs`、`JunctionCorner.cs`、`JunctionPlace.cs`、`JunctionArm.cs`、`JunctionFinder.cs`、`JunctionOutline.cs`、`JunctionRules.cs`、`RoadGap.cs`
- 変更: `Core/Drawing/RoadIndex.cs`
- テスト: `JunctionFinderTests.cs`、`JunctionRulesTests.cs`、`JunctionFixture.cs`

**受け渡し（出す）:**

```csharp
public sealed class Junction
{
    int Id;                                   // 含まれる交わりの、いちばん小さい番号
    IReadOnlyList<int> PlaceIds;              // 点か交わりの番号
    IReadOnlyList<int> RoadIds;               // 中にすっかり入った道路も含む
    IReadOnlyList<JunctionMouth> Mouths;      // 上から見て時計回り
    IReadOnlyList<JunctionCorner> Corners;    // Corners[i] は Mouths[i] と次の口の間
    IReadOnlyList<(int RoadId, RoadGap Gap)> Gaps;  // 道路のメッシュを切る区間
    Vec3 Position;
    bool CutsMedian;
}
public sealed class JunctionMouth { int RoadId; int PlaceId; bool LeavesForward; double Distance; bool IsMain; }
public sealed class JunctionCorner { double Length; bool IsShortened; bool IsCurve; }   // IsCurve: 角にせず、つないだ所
public readonly struct RoadGap { double Start; double End; }
public static class JunctionRules
{
    static int ClassOf(RoadType type);                    // 1〜4
    static double CornerLength(int firstClass, int secondClass);
    static bool CutsMedian(IReadOnlyList<RoadType> roads);
}
public sealed class JunctionFinder
{
    static IReadOnlyList<Junction> Find(RoadIndex index, IEnumerable<int> roadIds);  // その道路に関わる交差点。番号の順
}
// RoadIndex: IReadOnlyList<RoadGap> GapsOf(int roadId)、IReadOnlyList<Junction> JunctionsOf(int roadId)
//   どちらも覚えておき、Refresh で、変わった道路と、その交差点でつながる道路の分を忘れる
```

**進め方:**

- 場所（`JunctionPlace`）は3種類。`IsJunction` の交わり、端が付いた点、3本以上の端が集まる点。場所から出る道路（`JunctionArm`）を、10 m先への向きで時計回りに並べる。
- 口から左の縁に沿って内へ歩き、場所に着いたら、時計回りで次の道路へ移る。同じ道路の反対側ならそのまま進む。別の道路なら角を作る。口に着いたら終える。
- 縁の交点は、2本の縁だけで探す。場所を15 m越えた所まで縁を延ばし、交点がいくつかあれば、口に近いものを使う。
- まとめた交差点の中の短い縁は、両どなりの縁が直接交わり、長さが必要な角の半分ずつの和より短ければ、とばす。
- 角の長さは、道路の端までに入らなければ縮めて `IsShortened` にする。隣の場所では縮めない。口の範囲が同じ道路の上で重なったら、2つを1つにまとめて計算し直し、重なりがなくなるまで繰り返す。
- 場所から道路の端までが、縁の交点＋0.5 mより短い道路は口にせず、端まで `Gaps` に入れる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 級: 大通り1、街の2車線2、住宅街4、田舎の2車線2、30 km/hの2車線3。CornerLength: 10通りの表のすべて
// 口の距離（交わりから。誤差1 cm）:
//   街×街 90度 → 12.57 が4つ。大通り×街 → 大通り12.57、街18.32。街×住宅街 → 街6.12、住宅街7.62
//   田舎の2車線×細い道 → 3.62 と 5.62。街×街 60度 → 19.5（誤差5 cm）
// 丁字（枝道）→ 口3つ、角3つ。向かい側の角は IsCurve。Id は点の番号。端が2本の点 → 交差点なし
// 5本の端 → 口5つで時計回り。Id と口の並びは、道路を足す順を変えても同じ場所を指す
// 立体交差、IsIgnored、TooSharp → 交差点なし
// 間16 mの2つの十字（大通り×街2本）→ 1つにまとまり、口6つ。Id は小さいほう。60 m → 2つ
// 食い違いの丁字（間8 m）→ 1つ、口4つ
// 交わりの3 m先で終わる道路 → 口にならず、Gaps がその道路の端まである。8 m先 → 口になり、IsShortened
// 分離帯: 大通り×街 → 切る。大通り×住宅街 → 切らない
// 点に大通り（0度）、街（170度）、街（60度）が集まる → 口3つ、どの口も点から0.5 m以上
// RoadIndex: 交わる道路を動かして Refresh → 相手の道路の GapsOf も新しい値
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `交差点の口と角を計算できるように`

---

### Task 5: 道路のメッシュと置く物を、口で切る

**ファイル:** 変更: `Core/Mesh/RoadMeshBuilder.cs`、`Core/Objects/RoadObjectPlacer.cs`。テスト: `RoadMeshGapTests.cs`、`RoadObjectPlacerTests.cs`

**受け渡し:**

- 使う: `RoadGap`、`RoadIndex.GapsOf`
- 出す: `RoadMeshBuilder.Build(shape, type, ranges, quality, IReadOnlyList<RoadGap> gaps)` と `RoadObjectPlacer.Place(shape, type, ranges, quality, IReadOnlyList<RoadGap> gaps)`。前の引数の形は残し、切れ目なしとして扱う

口の距離は、メッシュの頂点が必ず来る距離に加える。口には切り口のふたを作らない。破線の並びと区切りの位置は、切っても変えない。置く物は、切れ目の前後2 mにも置かない。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 100 mの道路に切れ目 40〜60 → 40と60の間に頂点がない。40と60に頂点がある。路面の面積は切れ目なしの8割
// 切れ目が0から → 始点側に面がない。全長 → 部品0。隣り合う2つの切れ目 → 間だけが残る
// 切れ目の外の頂点は、切れ目なしのメッシュと同じ位置（破線を含む）。gaps が空 → 前と完全に同じ
// 街路樹 20 mおき、切れ目 40〜60 → 38〜62 にない。ほかの木の位置は変わらない
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `道路のメッシュを交差点の口で切れるように`

---

### Task 6: 交差点のメッシュ

**ファイル:**

- 作成（`Core/Junctions/`）: `JunctionMeshBuilder.cs`、`JunctionEdge.cs`（縁に沿った断面の並び）、`JunctionSurface.cs`（中の面）、`PolygonFiller.cs`
- テスト: `PolygonFillerTests.cs`、`JunctionMeshTests.cs`、`JunctionMeshSpeedTests.cs`

**受け渡し（出す）:**

```csharp
public static class JunctionMeshBuilder { static RoadMesh Build(RoadIndex index, Junction junction, MeshQuality quality); }  // 部品は1つ
internal static class PolygonFiller
{
    // 上から見た多角形を三角形に分ける。inner は面の中に足す点
    static bool TryFill(IReadOnlyList<Vec3> outline, IReadOnlyList<Vec3> inner, out List<int> triangles);
}
```

**進め方:**

- **縁**: 車道の外側の帯（路肩の外の側溝、縁石、歩道、側面）を、外周の線に沿って並べる。断面は `SectionPlan.PieceAt(d).At(d)` を使うので、場所ごとの変更も効く。帯の種類が同じ2本なら、角の中で幅と高さをなめらかに変える。片方にだけ歩道があれば、その帯で角を回り、終わりに切り口のふたを付ける。歩道の外側は、角の両端を直線で結ぶ。
- 歩道の幅は、向かいの縁石までの距離の半分を超えないようにする。
- **中の面**: 主の道路の車道を、口から口まで、元の断面のまま通す。分離帯を切るときは、その幅を車道の高さで埋める。外周のうち主の縁から離れた区間ごとに、主の縁との間を `PolygonFiller` でふさぐ。口の線には、道路の断面と同じ頂点を並べる。
- 主が2本の端の組なら、150度以上でまっすぐに近いときだけ、間を曲線でつないで通す。それ以外と、左右に分けてふさげないとき（面積が外周と合わない、15 %より急な面ができる）は、全体を1つの面にし、場所の点を `inner` に入れる。
- `PolygonFiller` は、角を1つずつ切り取る方法で分け、そのあと細長い三角形を辺の入れ替えで減らす。
- 線は引かない。UVは、アスファルトと歩道が上から見た位置（m）、縁石が縁に沿った長さ。法線は、面の種類ごとに頂点でならす。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// PolygonFiller: 四角、L字、一直線に並ぶ点のある形 → 面積が元と同じ、すべて上向き。8の字 → false
// 口の頂点: 街×街、大通り×住宅街、60度、丁字、5本 → 口の線の上の頂点が、同じ粗さの道路のメッシュと1 mm以内で1対1に合う
//   （3つの粗さと、当たり判定用のすべてで）
// 十字の面: 路面に下向きの三角形がない。路面の面積が外周の面積と0.1 %以内で合う。ふたのない穴は、口の所だけ
// 主の車道: 大通りが上り5 %でも、大通りの路面の高さは、切れ目なしのメッシュと同じ
// 丁字の向かい側 → 縁石と歩道が途切れずに続く。そこに「縁石なし」の範囲 → 交差点の中でも縁石が下がる
// 街×田舎 → 歩道は角を回って終わり、田舎の道路の口には歩道がない。田舎×細い道 → 歩道も縁石もない
// 分離帯: 大通り×住宅街 → 分離帯が通る。大通り×街 → 交差点の中に分離帯がなく、口で閉じている
// まとまった交差点（間8、12、16、30 m）、大通り2本の間が8 m → 上の「十字の面」と同じ条件
// 決まった種から作る、3〜5本の端500通りと、2本の交差500通り（30度以上）→ すべて「十字の面」と同じ条件
// 種類がない道路を含む交差点 → 幅4 mとして作れる。2回作る → 完全に同じ
// 速さ: 1 kmの道路1本と交差点5つ → 交差点の計算とメッシュ（3つの粗さと当たり判定）が、Releaseで25 ms以内
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo`、速さは `dotnet test -c Release --nologo --filter JunctionMeshSpeed` → 失敗0
- [ ] **手順5: コミット** `交差点のメッシュを作れるように`

---

### Task 7: 警告と、決める前の見本

**ファイル:**

- 作成: `Core/Junctions/JunctionChecker.cs`
- 変更: `Core/Checks/RoadWarningKind.cs`、`Core/Drawing/RoadDrawing.cs`、`Core/Editing/RoadEditing.cs`、`Pkg/Editor/Drawing/DrawingText.cs`
- テスト: `JunctionCheckerTests.cs`、`RoadDrawingTests.cs`、`RoadEditingTests.cs`、`Pkg/Tests/Editor/DrawingTextTests.cs`

**受け渡し（出す）:** `public static IReadOnlyList<PlacedWarning> JunctionChecker.Check(RoadIndex index, IEnumerable<int> roadIds)`。`DrawingPreview.Warnings` と `EditPreview.Warnings` の後ろに足す。

| `RoadWarningKind` | 条件 | 文 |
|---|---|---|
| `ManyMouths` | 口が5つ以上 | 道路が5本集まっている（目安は4本まで） |
| `SharpCrossing` | 隣の口との角度が60度未満 | 交わる角度 45度 は目安の60度より小さい |
| `TooSharpCrossing` | `Kind` が `TooSharp` | 交わる角度が15度より小さいので、交差点にしない |
| `SteepJunction` | 口から外へ10 mまでの勾配が2.5 %超 | 交差点のそばの勾配 4.0 % は目安の2.5 % より急 |
| `LowClearance` | 高さの差 − 0.30 m が4.5 m未満 | 上の道路との間が 3.2 m しかない（目安は4.5 m） |
| `ShortCorner` | `IsShortened` | 道路が短く、角を小さくした |
| `HeightMismatch` | 交わりの高さが1 cm以上ずれている | 交わる道路の高さが 0.12 m ずれている |

`LowClearance` は、`IsIgnored` でない立体交差だけで調べる。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 表の7つ: 境目の両側（4本と5本、59度と61度、14度と16度、2.4 %と2.6 %、間4.4 mと4.6 m）で、出ると出ないを確かめる
// 警告の場所: 交差点の警告は交わりの位置、角は角の位置
// 引く途中: 高さの違う広い道路を狭い道路に重ねる → 見本の ChangedRoadIds に狭い道路が入り、元の道路網は変わらない
// 動かす途中: 立体交差の間が4.4 mになる → EditPreview.Warnings に LowClearance
// 交差点と関係ない道路の警告は、前と同じ
// DrawingText: 7つの文が、表のとおりに出る
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` とUnityのテスト → 失敗0
- [ ] **手順5: コミット** `交差点の警告を、決める前に見せるように`

---

### Task 8: Unityで表示する

**ファイル:**

- 作成: `Pkg/Runtime/Unity/JunctionView.cs`、`Pkg/Runtime/Unity/RoadViewParts.cs`（`RoadView` から、粗さごとの部品と当たり判定を作る所を移す）
- 変更: `Pkg/Runtime/Unity/RoadView.cs`、`RoadNetworkComponent.cs`
- テスト: `Pkg/Tests/Editor/JunctionDisplayTests.cs`、`RoadTestScene.cs`、`RoadPreviewTests.cs`

**受け渡し（出す）:**

- `public sealed class JunctionView : MonoBehaviour`。`int JunctionId`、`IReadOnlyList<int> RoadIds`、`bool IsPreview`。名前は `交差点 {番号}` と `仮の交差点 {番号}`。シーンには保存しない
- `RoadNetworkComponent.IsRoad(Collider)` は、交差点の当たり判定でも true

**進め方:**

- `Rebuild(ids)`: 変わった道路に関わる交差点を、前の表示と新しい計算の両方から集める。その交差点と、`GapsOf` が変わった道路だけを作り直す。
- `ShowPreview`: 仮の道路網の `RoadIndex` を1つ作り、同じ集め方で隠す表示と仮の表示を決める。口の位置が変わった相手の道路も、仮の表示にする。
- 当たり判定は、`HasColliders` がオンで、つながる道路のどれかの `HasCollider` がオンなら付ける。
- 種類が見つからない道路だけの交差点は、`Materials.Missing` を使う。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 交わる2本を引く → 「交差点」が1つ、子の並びに道路2つ。Undo 1回 → 道路1本に戻り、切れ目もなくなる。Redo → 戻る
// 関係ない道路を動かす → 交差点の表示は同じオブジェクトのまま。交わる道路を動かす → 相手の道路も作り直される
// 口の位置が変わらない道路 → 作り直されない
// 上から下へ光線を、交差点の中を0.5 mおきに → すべて当たる。道路から口をまたいで歩いても、高さの段差が5 mm以下
// 当たり判定: 2本ともオフ → なし。片方だけオン → あり。HasColliders オフ → なし
// ShowPreview → 元の道路網と、保存するデータは変わらない。EndPreview → 前の表示に戻り、仮の表示は0
// 版3のデータ（枝道つき、重なりつき）→ 枝道の付け根に交差点ができる。重なりは交差点にならない。Version は3のまま
// シーンを保存して開く → 交差点の表示はファイルに入らず、開いたあとに作られる。複製する → 二重にならない
// 再生中に AddRoad → 交差点ができる
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → `JunctionView` がないというコンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** Unityのテスト → 失敗0。前からあるテストで子の数を数えているものは、`RoadTestScene.Roads` を `RoadView` だけにして直す
- [ ] **手順5: 速さを測る** 1 kmの道路1本と交差点5つで、角を動かす仮の表示を20回。中央値を `progress.md` に書く。50 msを超えたら、原因を調べて直す
- [ ] **手順6: コミット** `交差点をUnityで表示する`

---

### Task 9: 「交差点にしない」と「重なりを交差点にする」

**ファイル:**

- 変更: `Pkg/Editor/Editing/RoadMenu.cs`、`Pkg/Editor/Editing/SelectionPanel.cs`、`Pkg/Editor/Drawing/DrawingGuides.cs`、`DrawingText.cs`、`RoadDrawingTool.cs`、`Pkg/Editor/RoadNetworkComponentEditor.cs`、`Core/Drawing/RoadIndex.cs`
- テスト: `Pkg/Tests/Editor/JunctionMenuTests.cs`、`RoadEditorToolsTests.cs`

**受け渡し:**

- 使う: `SetCrossingIgnored`、`AddCrossings`、`OverlapFinder.Find`、`RoadIndex.JunctionsOf`
- 出す: `RoadIndex.Overlaps`（覚えておき、`Refresh` で、変わった道路の分だけ調べ直す）

**画面:**（場所と文は提案）

| 場所 | 出るもの |
|---|---|
| 交差点の中で右クリック | 「交差点にしない」。交わりがいくつかあれば、クリックした所にいちばん近いもの |
| 「交差点にしない」にした所で右クリック | 「交差点にする」 |
| 重なりの上で右クリック | 「重なりを交差点にする」（その1か所） |
| 道路を選んだときの欄 | 「重なりを交差点にする（3か所）」。選んだ道路の分。0か所なら灰色 |
| 道路網のインスペクター | 「交差点になっていない重なりが 3か所あります」と、全部を変えるボタン。0か所なら出さない |
| 「道路を引く」の画面 | 重なりにオレンジの点。マウスを近づけると「重なり（右クリックで交差点にできる）」 |

枝道の付け根と、端が集まる交差点では「交差点にしない」を灰色にし、「道路の端がつながっているため」と理由を添える。立体交差では出さない。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 十字の中を右クリックして「交差点にしない」→ 交差点の表示が消え、道路の切れ目もなくなる。Undo 1回で戻る
// もう一度右クリック → 「交差点にする」。選ぶと、同じ番号で戻る
// 丁字の付け根 → 灰色で、理由が出る。立体交差 → 項目がない。道路の途中 → 項目がない
// 重なり3か所の古いデータ: 1本を選ぶ → 欄の数は、その道路の分。押す → その分だけ交差点になる
//   インスペクターのボタン → 残りも全部。0か所になると、文とボタンが消える。どれもUndo 1回で戻る
// 新しい版のデータ → ボタンが使えない
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → 項目が見つからずに失敗
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` とUnityのテスト → 失敗0
- [ ] **手順5: コミット** `重なりを交差点に変える操作と、交差点にしない操作を足す`

---

### Task 10: 見本のシーンと仕上げ

**ファイル:** `UnityProject/Assets/Tools/Editor/SampleSceneBuilder.cs`、`ScenePhotographer.cs`、`UnityProject/Assets/Scenes/RoadTypes.unity`、`docs/claude/progress.md`、`CLAUDE.md`、設計書

- [ ] **手順1: 見本を足す** 今ある道路の後ろに、`z = -150` の線に沿って80 mおきに並べる。十字（大通り×街）、丁字（街に住宅街）、60度の斜め（街×街）、5本の端、立体交差（高さ6 m）、近い交差点（街に住宅街2本、間12 m）、歩道のない十字（田舎×細い道）
- [ ] **手順2: 写真を撮って見る** 上からと、目の高さ（1.6 m）から、1つずつ。口のすき間、縁石の途切れ、路面の暗い筋、浮いた面がないことを確かめる。引いている途中の見本も1枚撮る。見つけた崩れは、再現するテストを書いてから直す
- [ ] **手順3: 全部を確かめる** `dotnet test --nologo`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順4: 資料を直す** 設計書に、作って変わった点を写す。`progress.md` に、決まりと見送った点を書く。`CLAUDE.md` は100行以内に収める
- [ ] **手順5: コミット** `交差点の見本と資料を足す`
- [ ] **手順6: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順7: Unityを操作して最低限の確認をする** 引く、交わらせる、動かす、交差点にしない、Ctrl+Z
- [ ] **手順8: PRを作る** 操作感は、5つ目のPRのあとにまとめて見てもらう。今回ユーザーに頼むのは、次の4つだけ

  1. 十字、丁字、斜めの、角の丸みと歩道の形。
  2. 交差点の広さが、本物に比べて大きすぎたり小さすぎたりしないこと。
  3. 高さの違う道路を重ねたときの、坂のつながり方。
  4. 自分のシーンを開いて、枝道の付け根がおかしくなっていないこと。
