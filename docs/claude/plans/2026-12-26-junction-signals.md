# 信号 実装計画

> **実行するエージェントへ:** superpowers:subagent-driven-development または superpowers:executing-plans を使い、タスクごとに進める。進み具合は、各手順のチェックボックス（`- [ ]`）に記録する。

**目標:** 信号のある交差点に、日本の信号機が自動で立ち、時刻に合わせて食い違いなく色が変わる。色はプログラムから読めて、固定もできる。途中の横断歩道には、押しボタン式の信号を付けられる。

**仕組み:** 色は、時刻と秒数とずらす量だけから計算する。動きを覚えておくのは、押しボタンと固定だけ。計算はすべてCoreに置き、Unity側は結果を見て材質を替えるだけにする。

**使うもの:** Unity 6000.3.16f1、Unity Test Framework、C# 9.0、NUnit、Blender 5.2（信号機のモデルだけ）

**設計書:** [2026-12-25-intersections-design.md](../specs/2026-12-25-intersections-design.md)。この計画は「作る順番」の3つ目を扱う。秒数と寸法の出典は [road_standards.md](../road_standards.md) の「信号の秒数、動き、大きさ」。

**ここで作らないもの:**

- 右折の矢印信号と右折車線、待ち時間の目盛りが付いた歩行者用の信号機（どちらも6つ目のPR）、点字ブロック（4つ目）、交差点をクリックして選ぶ操作（5つ目）。
- 車線のつながりを手で直す道具（車の段階）。このPRでは、計算して読めるようにするだけ。
- 当たり判定から交差点の番号を調べる方法。色は道路網の番号と口で読めるので、信号には要らない。
- 1灯だけの点滅信号、予告信号、自転車用、音の出る装置。作る予定は、まだない。

## 設計書から変える所

調べて分かったことと、作り方を詰めて変えたほうがよいと判断した所。この計画の了解で決まりとし、Task 10で設計書に写す。

| 設計書 | この計画 | 理由 |
|---|---|---|
| 青は主40秒、もう一方25秒 | 最初の値は同じ。広い道路を渡る歩行者に足りないときは、足りる秒数まで自動で延ばす。手で短くしたときも同じ | 青と点滅の合計で渡りきれることが、国内の決まり。25秒で足りるのは、車道の幅が23 mまで |
| 歩行者は、車が黄になる前に赤を終える | 赤になってから車が黄になるまで、2秒あける | ほとんどの交差点で1秒以上あけている |
| 点滅は、長さの半分を渡る秒数 | 同じ。ただし、短い横断歩道でも4秒は点滅させる | よくあるのは4〜10秒 |
| 青は道路1本ずつ | 向かい合う道路の端どうし（一直線から30度以内）も、1本とみなす | 4本の端が集まった十字で、向かい合う2本が別々に青になると、待ち時間が長く、実際とも違う |
| 書かれていない | 一緒に青になる車の道路がない横断歩道には、歩行者だけの番を足す | 2本の端をつないだ所を信号にすると、歩行者が一度も青にならない |
| 夜の点滅の終わりは5時 | 5時から、1周の秒数以内で交差点ごとにずれる | 昼の動きを、ずらす量に合わせてちょうど始められる。近い信号は一緒に始まる |
| 点滅の前後に、すべて赤をはさむ | 昼から点滅へは、すべて赤のあとに移る。点滅から昼へは、主を黄3秒、すべて赤のあとに主を青にする | 黄の点滅から急に赤になると、車が止まれない。移り方の資料は見つからず、提案のまま |
| 灯器は、薄いLEDの横型と縦型 | 厚い箱と長いひさしの古い型も、横型、縦型、歩行者用を作り、新旧を混ぜる | ユーザーの希望。どの交差点も同じ見た目になるのを防ぐ。全国の車用の約15 %は、まだ電球（2026年3月末） |
| 欄で変えるものに、秒数がある | 主の青、ほかの青、黄、すべて赤の4つ。1周の合計は表示だけ | 直接決めるのは4つで足りる |

## 全体の制約

- 名前空間は `RoadGenerator.Core`、`RoadGenerator.UnityRuntime`、`RoadGenerator.UnityEditorTools`。1ファイル1型。privateフィールドは `_camelCase`。
- `Pkg/` は `Packages/com.eyunya11.roadgenerator/`、`Core/` は `Pkg/Runtime/Core/`。保存するデータは `Core/Network/`、信号の計算は新しい `Core/Signals/`、置き場所と車線のつながりは `Core/Junctions/` に置く。Coreのテストは `tests/RoadGenerator.Core.Tests/`（publicなものだけを使う）、Unityのテストは `Pkg/Tests/Editor/`。
- Coreは .NET Standard 2.1 と C# 9.0。`UnityEngine` とNuGetパッケージに依存させない。`record` と `init` は使わない。
- `RoadNetworkEditor` は1000行を超えているので、操作の中身は `EquipmentEditing` に書き、エディタには入り口だけを足す。
- 長さはメートル、時間は秒。1日の時刻は0時からの秒数（`double`）。車は左側通行。同じ入力からは同じ結果を出す。
- 口の番号は `Junction.Mouths` の順（0から）。画面では1から数える。
- 画面の文は日本語。メニューの名前は `DrawingText.InMenu` を通す。
- ブランチは `feature/junction-signals`。git worktreeは使わない。コミットメッセージは日本語。
- Unityのテストは、CLAUDE.mdのEditModeのコマンドで実行する。**先に、エディタで `UnityProject` を開いていないことを確かめる。開いていたら閉じてもらい、勝手に終了させない。** 以下「Unityのテスト」と書く。
- ファイルを足したタスクでは、Unityで一度開いてできた `.meta` も同じコミットに入れ、`bash tools/check-meta.sh` の終了コード0を確かめる。
- `UnityProject/ProjectSettings/URPProjectSettings.asset` はコミットに入れない。

## 先に試して分かったこと

捨てる計算で、下の「主な決まり」の秒数と1日の動きを、0.25秒きざみで25時間分動かした（番が2つと3つ、夜の点滅のありとなし、合わせて5通り）。

- 色は、青、黄、赤の順にだけ変わり、2つの番が一緒に青や黄になることはなかった。0時と5時をまたいでも同じ。
- 「確かめに使う値」の秒数は、この計算と合っている。

## 主な決まり

「提案」は、資料に数字がなく、ここで決めた値。

### 番と秒数

「番」は、同じときに青になる口の集まり。

| 項目 | 決まり |
|---|---|
| 番の分け方 | 主の2つの口で1つ。ほかは、同じ道路の口で1つ。違う道路の端でも、一直線から30度以内で向かい合えば1つ |
| 番の順 | 主が最初。続いて、主の1つ目の口から時計回りに見つけた順 |
| 入る車線がない番 | 車の番を作らない |
| 横断歩道の番 | その口を含まない番のうち、向きが横断歩道といちばん平行な道路の番。同じなら先の番。なければ、歩行者だけの番を最後に足す |
| 横断歩道の長さ L | その口の車道の幅（`2 × Half`）。歩く速さは秒速1 m |
| 歩行者の点滅 | L の半分を1秒単位に切り上げ、4秒以上 |
| 歩行者の青 | 車の青と同時に始まる。長さは、車の青から点滅と2秒を引いた残り |
| 車の青の下の限り | 「L」と「点滅＋5秒（提案）」の大きいほうに、2秒を足した秒数。番に横断歩道が2つ以上あれば、いちばん長いもの |
| 黄、すべて赤 | 3秒、2秒 |
| 歩行者だけの番 | 上の「下の限り」と同じ長さ。黄はなく、すべて赤をはさんで次へ移る |
| 手で変えられる範囲 | 秒数は0より大きく600以下。0は「自動」として保存する |

### 1日の動き

| 項目 | 決まり |
|---|---|
| 1日の始まり | 5時に、ずらす量を足した時刻。ここから主の青で始まる |
| 1日の余り | 1周の秒数で割りきれずに余った分は、その日の最後の主の青を延ばして使う。0時や5時に、色が途中で飛ばないようにするため |
| 一緒に青にする信号 | 同じ道路が主で、道路に沿って150 m以内に続く信号。番の秒数がどれも同じものだけ。次々につながれば、全部を1つの組にする |
| ずらす量 | 組の中でいちばん小さい交差点の番号から決める、1秒単位の数（0以上、1周未満） |
| 夜の点滅の自動 | 口の道路が、どれも車線2本以下ならオン。中央線のない道は1本と数える |
| 点滅の時間 | 始まりは、交差点の番号で決めた23:00〜23:59の1分単位。終わりは5時に、ずらす量を足した時刻 |
| 点滅の色 | 主が黄の点滅、ほかが赤の点滅、歩行者用は消す |
| 点滅の速さ | 1秒に1回。0.5秒つき、0.5秒消える（提案）。歩行者の青も同じ |
| 昼の長さが1周に足りない | 1日中点滅させる |
| 始まりと終わりが同じ時刻 | 点滅しない。両方を手で同じにする入力は断る |
| 時刻を渡さないとき | 再生開始を昼の12時として秒数を数える。夜の点滅はしない |
| 編集画面 | 主が青の状態で止めて見せる。押しボタン式は、車が青 |

### 押しボタン式の横断歩道

| 項目 | 決まり |
|---|---|
| ふだん | 車が青、歩行者が赤。夜も同じ |
| 押したあと | 8秒待つ → 黄3秒 → すべて赤2秒 → 歩行者の青 → 点滅 → すべて赤2秒 → 車の青 |
| 歩行者の青と点滅 | 点滅は交差点と同じ。青は、L と5秒の大きいほう |
| 続けて押したとき | 車の青を40秒は続けてから黄にする。待っている間と歩行者が青の間は、押しても変わらない。点滅が始まったあとに押した分は、次の回になる |
| 時刻が大きく飛んだとき | ふだんの色に戻す |

### 置き場所と大きさ

| 項目 | 決まり |
|---|---|
| 柱の位置 | 車道の端から0.65 m外（標識と同じ）。横断歩道があれば、交差点から見て外側の端の0.3 m先（提案）。なければ口の位置 |
| 車用 | 入る車線のある口ごとに1つ。その口から見てまっすぐ先（左右60度以内でいちばん正面）の口の、運転席から見て左の柱に付ける |
| まっすぐ先に口がないとき | 入る車線の左端を前へ延ばし、向こう側の車道の縁と交わる所に柱を立てる。交わらなければ、手前の口の左 |
| 車用の向き | 入る車線の中央の、停止線の所を向く |
| 歩行者用 | 横断歩道の両端の柱に1つずつ。反対側の端を向く |
| 柱の共有 | 1つの場所に柱は1本。車用が付けば高い柱、歩行者用だけなら低い柱 |
| 車用の横型 | 灯器は高さ0.35 m、幅1.05 m、奥行0.09 m。腕1.5 mの先に付き、下の端は5.5 m |
| 車用の縦型 | 上の大きさを縦にしたもの。腕0.5 m、下の端は5.0 m |
| 車用の古い型 | レンズの径0.30 m。箱は高さ0.45 m、幅1.25 m、奥行0.20 m、ひさしは長さ0.30 m、前傾5度（レンズの径のほかは提案）。縦型は、箱を縦にしたもの。腕の長さと下の端は、新しい型と同じ |
| 歩行者用の古い型 | 2段の箱。高さ0.95 m、幅0.45 m、奥行0.25 m、ひさしは長さ0.20 m（提案）。背景が色で光り、人の形は白（提案） |
| 新旧の決め方 | 1つの交差点の中では、車用も歩行者用も同じ。自動なら番号から決め、10か所に2か所を古い型にする（提案。電球の割合より少し多め）。道路網の設定で「混ぜる」「新しい型だけ」「古い型だけ」、交差点ごとに「自動」「新しい型」「古い型」を選べる。押しボタン式の横断歩道は、道路網の設定だけに従う |
| 歩行者用 | 2段の箱。高さ0.80 m、幅0.35 m、奥行0.12 m（提案）。下の端は3.0 m |
| 高い柱、低い柱 | 太さ0.19 m、高さ7.5 m。太さ0.11 m、高さ4.0 m（提案） |
| 押しボタンの箱 | 中心が1.1 m。横断歩道の側を向く |
| 重なり | 交差点と途中の横断歩道の近くには、前から街路樹と街灯を置かない。信号のある口には「止まれ」の標識も立たない |

### 車線のつながり

| 項目 | 決まり |
|---|---|
| まっすぐ | 同じ番の向かいの口。なければ、一直線から45度以内でいちばん正面の口 |
| 左と右 | 入る口から時計回りに見て、まっすぐの口より前が左、あとが右。まっすぐがなければ、曲がる向きで分ける |
| 入る車線が1本 | 行ける口すべて |
| 2本以上 | 左端は左とまっすぐ、右端はまっすぐと右、間はまっすぐ。まっすぐがなければ、右端は右、ほかは左。行き先のない車線は、いちばん近い向きへ |
| 出る車線 | まっすぐは左から同じ順番。足りなければ、いちばん右の車線へ合流。左折は左端から、右折は右端から |
| 中央分離帯を切らない所 | 時計回りに、入る口から次の主の口までにだけ行ける。枝道は左折で出るだけ、主からは左折で入るだけになる |
| しないこと | Uターン、出る車線のない口へ行くこと |
| 曲線 | 車線の中央を通る。同じ道路のまっすぐは道路の線に沿い、ほかは両端の向きに合わせた曲線。点の間は1 m以下 |

### 確かめに使う値

標準の種類どうしの十字、すべて自動のとき。

| 組み合わせ | 主の番 | もう一方の番 | 1周 | 夜の点滅 |
|---|---|---|---|---|
| 街の2車線どうし（L は7 mと7 m） | 青40（歩行者の青34、点滅4、赤2） | 青25（19、4、2） | 75秒 | あり |
| 大通りと街の2車線（主を渡る L は15.5 m） | 青40（34、4、2） | 青25（15、8、2） | 75秒 | なし |

- 86,400秒は75秒で割りきれるので、余りは0。3つの番（40、25、25）なら1周105秒、余り90秒で、最後の主の青は130秒。
- 車道の幅が26 mの道路を渡る番は、25秒でなく28秒。

## 見落としやすい点

かっこの中は、確かめるテストの場所。

1. 0時と5時をまたいでも、青が急に赤になったり、2つの番が一緒に青になったりしない（Task 3）
2. 信号の間に別の道路をつないで交差点がまとまったり、道路を分けたりしても、変えた秒数と押しボタンが残る（Task 1）
3. 再生中に道路を編集しても、ほかの交差点の色、固定、押しボタンの途中が戻らない（Task 4）
4. モデルの組に信号の欄がない、前から使っているアセットでも、エラーを出さない。色は読める（Task 8）
5. 一時停止、早送り、時刻の巻き戻しをしても、色と点滅が時刻どおりになる（Task 4、8）

---

### Task 1: 保存するデータ

**ファイル:**

- 作成（`Core/Network/`）: `SignalEdit.cs`、`SignalStyle.cs`、`SignalAge.cs`
- 変更（`Core/Network/`）: `JunctionEdit.cs`、`RoadCrosswalk.cs`、`RoadNetwork.cs`、`EditError.cs`、`EquipmentEditing.cs`、`RoadNetworkEditor.cs`、`JunctionEditUpdater.cs`、`RoadNetworkDiff.cs`、`RoadNetworkValidator.cs`。ほかに `Core/Editing/RoadEditing.cs`、`Core/Junctions/Junction.cs`、`Pkg/Editor/Drawing/DrawingText.cs`
- テスト: `SignalDataTests.cs`、`JunctionEditFollowTests.cs`、`RoadNetworkDiffTests.cs`、`RoadNetworkValidatorTests.cs`

**受け渡し（出す）:**

```csharp
public enum SignalStyle { Horizontal, Vertical }
public enum SignalAge { Auto, New, Old }              // 道路網の設定では、Auto が「混ぜる」

[Serializable] public class SignalEdit
{
    public SignalStyle Style;
    public SignalAge Age;
    public double MainGreen, OtherGreen, Yellow, AllRed;   // 0は自動
    public EquipmentChoice Night;
    public double NightStart, NightEnd;                    // 0時からの時間。0は自動、0時は24
    public bool IsEmpty { get; }
    public bool IsSame(SignalEdit other);
    public SignalEdit Clone();
}

// JunctionEdit: public SignalEdit Signal = new SignalEdit();   IsEmpty と Clone に入れる
// RoadCrosswalk: public bool HasButton;
// RoadNetwork: CurrentVersion = 6、internal const int SignalsVersion = 6
// EditError.OutOfRange   「使えない秒数か時刻です」
public EditResult RoadNetworkEditor.SetSignal(int placeId, SignalEdit signal);
public EditResult RoadNetworkEditor.SetCrosswalkButton(int crosswalkId, bool hasButton);
public static EditResult RoadEditing.SetSignal(RoadNetworkEditor editor, Junction junction, SignalEdit signal);
// Junction: public SignalEdit Signal   手で変えた分。何も変えていなければ、空のもの
```

**進め方:** `RoadEditing.SetSignal` は `SetControl` と同じく、中の場所の番号のうち、空にするときは全部に、値を入れるときは `junction.Id` に書く。場所がまとまるときの選び方も、`Control` と同じ所（`MovePlace`）で決める。片方だけに変更があれば、それを残す。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// SetSignal(MainGreen 50) → Version が6。何も使わなければ、前と同じ版のまま
// 横断歩道に HasButton → Version が6。外しても横断歩道は残る。ない番号 → NotFound
// NaN、無限大 → NotFinite。負、601、時刻25、手で決めた始まりと終わりが同じ → OutOfRange。どれもデータは変わらない
// 空の SignalEdit を入れる → JunctionEdits から消える（ほかの変更があれば残る）
// 複製した道路網を変えても、元の秒数は変わらない
// 0.4 m隣に交わりができてまとまる、その道路を分ける → 秒数が残る（見落としやすい点2）
// 押しボタンの付いた道路を分ける、まとめる、逆向きにつなぐ → HasButton が残る
// 秒数だけ、新旧だけ、HasButton だけを変える → RoadNetworkDiff がその道路を返す
// 保存データに NaN や負の秒数 → InvalidNumber で知らせる。計算では自動として扱う（Task 2）
// 版5のデータを読む → 秒数はすべて自動、押しボタンなし
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `信号の設定と押しボタンを保存できるように`

---

### Task 2: 番と秒数

**ファイル:**

- 作成（`Core/Signals/`）: `SignalLight.cs`、`SignalTiming.cs`、`SignalPhase.cs`、`SignalPlan.cs`、`SignalPlanner.cs`
- テスト: `SignalPlanTests.cs`

**受け渡し（出す）:**

```csharp
public enum SignalLight { Off, Green, Yellow, Red, FlashingGreen, FlashingYellow, FlashingRed }

public sealed class SignalPhase
{
    public IReadOnlyList<int> Mouths { get; }       // 車が青になる口の番号
    public IReadOnlyList<int> Crosswalks { get; }   // 歩行者が青になる横断歩道の、口の番号
    public bool IsMain { get; }
    public double Green { get; }                    // 延ばしたあとの秒数
    public double ShortestGreen { get; }            // 歩行者が渡りきるのに要る秒数。横断歩道がなければ0
}

public sealed class SignalPlan
{
    public static SignalPlan Create(Junction junction);   // 信号でなければ null
    public IReadOnlyList<SignalPhase> Phases { get; }
    public double Yellow { get; }
    public double AllRed { get; }
    public double Cycle { get; }
    public SignalLight CarAt(int mouth, double second, double extra = 0);    // second は1周の中の秒数、extra は主の青を延ばす秒数
    public SignalLight WalkAt(int mouth, double second, double extra = 0);
}

// internal static class SignalTiming: FlashFor(length)、WalkFor(length)、ShortestGreenFor(length)
```

横断歩道のない口の `WalkAt` は `Off`、入る車線のない口の `CarAt` も `Off`。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 「確かめに使う値」の表の2行: 番の数、青、歩行者の青、点滅、1周
// 街×街を0.5秒きざみで1周: 主の口が青か黄の間、ほかの口は赤。歩行者が青か点滅の口は、車が赤
// 順番: 歩行者の赤 → 2秒 → 車の黄3秒 → すべて赤2秒 → 次の番の青
// 丁字路（街×街）: 番は2つ。枝道の横断歩道は主の番、主の横断歩道は枝道の番
// 街の端4本の十字 → 番は2つ。3本の端（120度ずつ）→ 主の2つの口で1つ、残りで1つ。5本の端 → 主が最初、残りは時計回り
// 近い丁字路2つがまとまった交差点 → 番は3つ。同じときに青になるのは1つだけ
// 一方通行の枝道（出ていくだけ）→ その口の CarAt は Off。主を渡る横断歩道は、歩行者だけの番で青になる
// 端2本をつなぎ、手で信号に → 車の番1つと、歩行者だけの番
// 車道の幅26 m → 渡る番の青は28秒。手で10秒にしても28秒。横断歩道をなしにすると10秒
// 壊れた保存データ（NaN、負）→ 自動の秒数
// 「止まれ」と「なし」の交差点 → null
// ランダムな交差点600通り: 2つの番が同時に赤以外にならない。どの横断歩道も1周に1回は青になる
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `信号の番と秒数を計算する`

---

### Task 3: 1日の動きと、近い信号

**ファイル:**

- 作成（`Core/Signals/`）: `SignalDay.cs`、`SignalNeighbors.cs`
- 作成（`Core/Geometry/`）: `Scrambler.cs`（`JunctionObjects.Scramble` を移し、両方から使う）
- 変更: `Core/Junctions/JunctionObjects.cs`
- テスト: `SignalDayTests.cs`、`SignalNeighborTests.cs`

**受け渡し（出す）:**

```csharp
public sealed class SignalDay
{
    public SignalDay(SignalPlan plan, Junction junction, double offset);
    public double Offset { get; }
    public bool FlashesAtNight { get; }
    public double NightStart { get; }   // 秒
    public double NightEnd { get; }     // 秒。ずらす量を含む
    public SignalLight CarAt(int mouth, double timeOfDay, bool allowsNight);
    public SignalLight WalkAt(int mouth, double timeOfDay, bool allowsNight);
}

public static class SignalNeighbors
{
    public static double OffsetOf(RoadIndex index, Junction junction);
    /// 150 mより近い、隣の信号までの道路に沿った距離。押しボタン式も含む。なければ null
    public static double? NearestWithin150(RoadIndex index, Junction junction);
}
```

`timeOfDay` は86,400で割った余りにしてから使う。負の値も受け付ける。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 夜なしの交差点を0.25秒きざみで1日分と少し: 色の変わる順は、いつも 青→黄→赤。飛ばない（見落としやすい点1）
//   1周が75秒（余り0）、105秒（余り90、最後の主の青が130秒）、手で決めた 41.5秒の青 の3通り
// 夜あり: 始まる直前はすべて赤。点滅の間、主は FlashingYellow、ほかは FlashingRed、歩行者は Off
//   終わりは、主が黄3秒 → すべて赤2秒 → 主の青。ほかの口は、その間ずっと赤
// 街×街 → 自動でオン。大通りを含む → オフ。手でオン、オフ → そのとおり。allowsNight が false → 点滅しない
// 始まりは23:00〜23:59。番号の違う60個の交差点で、同じ分に固まらない（いちばん多い分でも6個まで）
// 手で1:00〜4:30 → その時間だけ。日付をまたがない指定でも動く。昼が10秒しかない指定 → 1日中点滅。始まりだけを手で5:00にする → 点滅しない
// 同じ主の道路に100 mおきの信号3つ → ずらす量が同じ。1つだけ秒数を変える → その信号だけ別
// 100 mと160 m → 2つと1つに分かれる。主でない道路でつながっていても、そろえない
// NearestWithin150: 100 m隣 → 100（誤差0.1 m）。150.5 m → null。「止まれ」の交差点は数えない
// 離れた所に道路を足しても、ずらす量は変わらない
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0（標識の種類の割り当てが、前と変わらないことも含む）
- [ ] **手順5: コミット** `信号の1日の動きと、近い信号のそろえ方を足す`

---

### Task 4: 色を読む、固定する、ボタンを押す

**ファイル:**

- 作成（`Core/Signals/`）: `RoadSignals.cs`、`PushButtonCycle.cs`
- テスト: `RoadSignalsTests.cs`、`PushButtonTests.cs`

**受け渡し（出す）:**

```csharp
/// 道路網1つ分の信号。使うプログラムは、これだけを相手にする
public sealed class RoadSignals
{
    public RoadSignals(RoadIndex index);
    public void Refresh(RoadIndex index);           // 編集のあと。固定と押しボタンの途中は残す
    public void SetTimeOfDay(double seconds);       // 一度呼んだら、以後は渡された時刻だけで動く
    public void Advance(double seconds);            // 時刻を渡していないときだけ、昼の12時から進める
    public double Seconds { get; }                  // 点滅の計算に使う、今の時刻
    public IReadOnlyCollection<int> JunctionIds { get; }
    public SignalLight CarAt(int junctionId, int mouth);
    public SignalLight WalkAt(int junctionId, int mouth);
    public bool HoldGreen(int junctionId, int mouth);   // その口の番だけを青に固定し、ほかは赤
    public bool HoldRed(int junctionId);                // すべて赤に固定
    public void Release(int junctionId);
    public IReadOnlyCollection<int> ButtonIds { get; }  // 押しボタンのある、途中の横断歩道の番号
    public SignalLight CarAtCrosswalk(int crosswalkId);
    public SignalLight WalkAtCrosswalk(int crosswalkId);
    public bool Press(int crosswalkId);                 // 受け付けたら true
    public static bool IsLit(SignalLight light, double seconds);
}
```

**進め方:** 番号が見つからなければ、色は `Off`、操作は `false` を返す。交差点の計算は、初めて読まれたときに行う。固定は、口の番号でなく道路の番号と向きで覚え、編集で口が消えたら外す。固定と解除は、黄をはさまずにすぐ切り替わる。前後の時刻の差は、半日以内の近いほうに直して足し、0時をまたいでも押しボタンの途中が続くようにする。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 時刻を渡さず Advance → 12時からの色。11時間後でも点滅しない。渡したあとの Advance → 変わらない
// HoldGreen → その番の口だけ青、同じ番の歩行者は青、ほかは赤。HoldRed → すべて赤（歩行者も）。Release → 時刻どおり
// 夜の点滅中でも、固定が勝つ。入る車線のない口や、ない番号 → false
// 押す: 8秒間は車が青 → 黄3 → 赤2 → 歩行者の青7（Lが7 m）→ 点滅4 → 赤2 → 車の青
// 車の青が10秒だけ続いた所で押す → 40秒までは青のまま。待つ間にもう一度押す → 早まらない、false
// 点滅中に押す → 次の回。23:59:55 に押す → 0時をまたいで同じ順番で終わる
// 時刻を1時間戻す、進める → ふだんの色。次に押せば、普通に動く（見落としやすい点5）
// 押している途中と固定の間に、離れた道路を足して Refresh → 続きから（見落としやすい点3）
// 横断歩道を消す → Off。押しボタンを外す → ButtonIds から消える
// IsLit: 青、黄、赤は常に true、Off は false、点滅は x.0〜x.5 が true
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `信号の色を読み、固定し、ボタンを押せるように`

---

### Task 5: 車線のつながり

**ファイル:**

- 作成（`Core/Junctions/`）: `LaneTurn.cs`、`LaneLink.cs`、`JunctionLanes.cs`
- 変更: `Core/Junctions/MouthSection.cs`（出る車線）、`MouthLayout.cs`
- テスト: `JunctionLaneTests.cs`

**受け渡し（出す）:**

```csharp
public enum LaneTurn { Left, Straight, Right }

public sealed class LaneLink
{
    public int FromMouth { get; }
    public int FromLane { get; }                    // 進む向きに見て、左から0
    public int ToMouth { get; }
    public int ToLane { get; }
    public LaneTurn Turn { get; }
    public IReadOnlyList<Vec3> Path { get; }        // 入る口から出る口まで
}

public static class JunctionLanes { public static IReadOnlyList<LaneLink> Find(Junction junction); }
// MouthLayout: public IReadOnlyList<(double Left, double Right)> ExitLanes   左から順（出ていく向きに見て）
```

**進め方:** `MouthSection.FindEntryLanes` に向きを渡して、出る車線にも使う。中央線のない道は、車道が4 m以上なら左右に分け、未満なら同じ中央を通る。高さは、同じ道路のまっすぐは道路の面、ほかは `JunctionCurve.HeightAt` で両端をつなぐ。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 街×街の十字: 口ごとに左、まっすぐ、右の3本、合わせて12本
// 大通り×街: 大通りの左の車線は左とまっすぐ、右の車線はまっすぐと右。街の車線は、大通りの左端と右端の車線へ
// 街→大通りの丁字路の枝道: 左と右だけ。主の片方の口は左とまっすぐ、もう片方はまっすぐと右
// 大通り×住宅街（中央分離帯を切らない）: 枝道からは左だけ。大通りの手前の車線からだけ左で入る。向かいへの道はない
//   手で信号に変える → 分離帯が切れ、渡れる道が現れる
// 一方通行の枝道: 出ていくだけの口からは0本、入ってくるだけの口へは0本。左右非対称の種類でも、車線の順が合う
// 2車線から1車線へのまっすぐ → どちらも残った1本へ
// どの曲線も: 端が車線の中央（1 cm以内）、端の向きが車線の向き（1度以内）、車道の外に出ない、点の間は1 m以下
// 坂の交差点600通り: 曲線の高さと路面の差が5 cm以内
// 5本の端: 自分の口へ戻る道がない。どの口からも、ほかのすべての口へ行ける
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く** 路面との差が5 cmに収まらない形があれば、点ごとに路面の高さへ合わせる方法に替え、理由を設計書に書く
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `交差点の中の車線のつながりを計算する`

---

### Task 6: 信号機の置き場所

**ファイル:**

- 作成（`Core/Junctions/`）: `SignalPlacer.cs`
- 変更（`Core/Junctions/`）: `JunctionObjectKind.cs`、`JunctionObject.cs`、`JunctionObjects.cs`、`Junction.cs`（`HasSameShape` で灯器の形と新旧も比べる）。押しボタンの比較は `PlacedCrosswalk` と `RoadExtras`
- テスト: `SignalPlacerTests.cs`、`JunctionObjectTests.cs`、`RoadCrosswalkTests.cs`

**受け渡し（出す）:**

```csharp
public enum JunctionObjectKind
{
    StopSign, StopSignEnglish,
    TallPost, ShortPost, PushButton,
    CarSignal, CarSignalVertical, WalkSignal,
    OldCarSignal, OldCarSignalVertical, OldWalkSignal,
}

// JunctionObject に足す: public int Mouth   どの口の色を見せるか。標識、柱、ボタンは-1
// 途中の横断歩道では、車用も歩行者用も0
// JunctionObjects に足す:
public static IReadOnlyList<JunctionObject> PlaceAt(
    PlacedCrosswalk crosswalk, RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality,
    SignalAge ages = SignalAge.Auto);
// JunctionObjects.Place には、最後に SignalAge ages = SignalAge.Auto を足す（道路網の設定）
```

**進め方:** 灯器とボタンの `Position` は、柱の根元と同じにする。高さと腕はモデルが持ち、向きだけが違う。`JunctionObjects.Place` は、信号の交差点なら `SignalPlacer` の結果を返す。柱の根元の高さの求め方は、標識と共通の関数にまとめる。押しボタン式の車用は、進む向きごとに、横断歩道を越えた先の左の柱に付ける。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 街×街の十字: 車用4、歩行者用8、柱8（高い4、低い4）。同じ位置に柱は1本
//   車用は、受け持つ口から見て向かいの口の左の柱。向きは、受け持つ口の入る車線の停止線
//   歩行者用の2つは向かい合う。Mouth は、渡る横断歩道の口
// 丁字路の枝道の車用: 主の向こう側の縁から0.65 m外。枝道の左の車線の延長から1 m以内
// 斜め60度、5本の端、近い丁字路2つ: どの柱も、どの道路の車道の中にもない（端から0.5 m以上外）
//   どの車用も、受け持つ停止線から見て左右60度以内にあり、灯器の表が見える
// 横断歩道をなしにした口 → 歩行者用なし、柱は口の位置。出ていくだけの口 → その口を受け持つ車用なし
// 縦型に変える → CarSignalVertical になり、HasSameShape が false。秒数だけの変更 → true
// 新旧: 番号の違う交差点1,000個で、古い型が15〜25 %。連続する番号で交互にならない。同じ番号なら毎回同じ
//   1つの交差点の中では混ざらない。交差点の指定が、道路網の設定に勝つ。古い型の縦型 → OldCarSignalVertical
//   標識の種類の割り当てとは関係なく決まる。両方が同じ交差点にかたまらない
// 歩道のある所では、柱の根元が歩道の面（1 mm以内）。坂でも同じ
// 押しボタン式: 高い柱2、車用2、歩行者用2、ボタン2。一方通行 → 車用1、柱は高いのと低いの。ボタンなし → 0
// 交差点に近くて描けない横断歩道 → 0。置く物オフ → すべて0
// 街路樹と街灯（標準の大通り、間隔5 m）: どの信号の柱とも1 m以上離れる
```

- [ ] **手順2: 失敗を確かめる** `dotnet test --nologo` → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` → 失敗0
- [ ] **手順5: コミット** `信号機の置き場所を決める`

---

### Task 7: 信号機のモデル

作業はサブエージェントに任せる（ユーザーの指定）。大きさは「置き場所と大きさ」で決まっているので、Task 1のあとなら、いつ始めてもよい。返事を待つ間は、ほかのタスクを先に進める。

**ファイル:** 作成: `tools/models/signals.py`、`Pkg/Runtime/Unity/Standard/Models/` の `SignalTallPost.fbx`、`SignalShortPost.fbx`、`CarSignal.fbx`、`CarSignalVertical.fbx`、`WalkSignal.fbx`、`PushButton.fbx`、`OldCarSignal.fbx`、`OldCarSignalVertical.fbx`、`OldWalkSignal.fbx`

- [ ] **手順1: サブエージェントに頼む** `tools/models/stop_sign.py` と同じ作り方にする。渡す条件は次のとおり
  - 大きさと高さは「置き場所と大きさ」の表。原点は柱の根元、上が+Y、灯りの表が+Z。車用の腕は、灯器を正面から見て右へ延びる向き（モデルの−X）。灯器は柱の中心から腕の長さだけ離れて始まる。
  - 車用: 薄い箱、丸いレンズ3つ（径0.25 m）、LEDの粒が分かる浅い凹凸、短いひさし、15度の前傾、腕と柱に巻く金具。横型は正面から見て左から青・黄・赤、縦型は上から赤・黄・青。
  - 歩行者用: 2段の箱。上が赤で立つ人、下が青で歩く人。人の形は自作し、形で作る。画像とフォントは使わない。
  - 古い車用: 角を丸めた厚い箱に、径0.30 mの丸いレンズ3つと、レンズごとの長い筒形のひさし。レンズは、細かい格子の模様が分かる浅い凹凸。LEDの粒は入れない。灯りの順と取り付け方は、新しい型と同じ。
  - 古い歩行者用: 厚い2段の箱と四角いひさし。背景の全体が色で光り、人の形は白い。人の形は、新しい型と同じものを使う。
  - 押しボタン: 黄色い箱に、赤い丸いボタン。文字は入れない。柱: 根元のふたと、先のキャップ。
  - 材質の名前: `SignalBody`、`SignalPost`、`LampGreen`、`LampYellow`、`LampRed`、`WalkGreen`、`WalkRed`、`WalkFigureGreen`、`WalkFigureRed`（古い歩行者用の白い人）、`OldSignalBody`、`ButtonBox`、`ButtonRed`。灯りは、灯りごとに別の材質にする。
  - 三角形は、近くの形で車用3,000枚、歩行者用2,000枚（古い型も同じ）、柱とボタンは600枚まで。遠くの形はどれも150枚まで。遠くの形でも、灯りの材質は分ける。
  - 実在の製品、メーカーの印、管理番号の札を写さない。`road_standards.md` だけを渡す。
- [ ] **手順2: Claudeが確かめる** 面の数、大きさ、向き、灯りの順、裏返った面がないこと。Unityで、停止線の運転席から、歩道から、すぐ近くから、裏からの写真を撮る。昼と、暗い所の両方。新旧を並べた写真も撮る
- [ ] **手順3: ユーザーに写真を見せ、了解をもらう** 了解をもらうまでは、コミットせず、モデルの組にも入れない
- [ ] **手順4: コミット** `信号機のモデルを足す`

---

### Task 8: Unityで表示する

先に `unity:using-unity` を使う。

**ファイル:**

- 作成（`Pkg/Runtime/Unity/`）: `SignalHead.cs`
- 変更: `JunctionView.cs`、`RoadView.cs`、`GeneratedView.cs`、`RoadObjectSet.cs`、`RoadNetworkComponent.cs`、`Pkg/Editor/RoadNetworkMenu.cs`（`LacksObjects`）、`UnityProject/Assets/Tools/Editor/StandardObjectBuilder.cs`
- テスト（`Pkg/Tests/Editor/`）: `SignalDisplayTests.cs`、`RoadNetworkPlayModeTests.cs`

**受け渡し（出す）:**

```csharp
/// 灯器のモデルに付ける部品。灯りごとに、つけた材質と消した材質を替える
public sealed class SignalHead : MonoBehaviour
{
    // 保存する欄: 灯り（青、黄、赤）ごとの、材質の番号、つけた材質、消した材質。1つの灯りに、いくつでも入る
    public void Show(SignalLight light, bool isLit);   // 前と同じなら何もしない
}

// RoadNetworkComponent: public RoadSignals Signals { get; }
// RoadObjectSet: _tallPost、_shortPost、_carSignal、_carSignalVertical、_walkSignal、_pushButton、
//   _oldCarSignal、_oldCarSignalVertical、_oldWalkSignal
// RoadNetworkComponent: public SignalAge SignalAges { get; set; }   初めは Auto（混ぜる）
```

**進め方:**

- 再生中は毎フレーム、時刻を渡されていなければ `Advance(Time.deltaTime)` を呼び、見えている灯器に今の色を渡す。材質を替えるのは、変わった灯器だけ。
- 材質は、つけたものに `_EMISSION` を付けたアセットとして保存する。再生中に材質を作らない。書き出したアプリで、光る設定が省かれるのを防ぐためでもある。
- 編集画面では `RoadSignals` を動かさず、番の1つ目を青にして見せる。引いている途中の見本も同じ。
- 選んだ型の欄が空なら、新旧の違うもの、縦横の違うものの順に、代わりを使う。
- 交差点を作り直したら、すぐに今の色を入れる。1フレームだけ消えるのを防ぐ。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 街×街 → 柱8、車用4、歩行者用8。編集画面で主の口が青、ほかが赤、歩行者は主の番だけ青
// 再生中に SetTimeOfDay → 車用の材質が、Signals.CarAt と合う。青 → 黄 → 赤を1周。夜の点滅で、0.5秒ごとに替わる
// 時刻を渡さない → 進む。Time.timeScale が0 → 止まる（見落としやすい点5）
// 同じ色の間は、材質を替えない。灯器の欄の材質を直接書き換えない（元のアセットが変わらない）
// 組の欄が空、モデルに SignalHead がない → エラーなし。Signals で色は読める（見落としやすい点4）
// 秒数だけを変える → 交差点を作り直さず、動きだけ変わる。Undo 1回で戻る。縦型や古い型に変える → その交差点だけ作り直す
// 道路網の設定を「新しい型だけ」に → 手で古い型にした交差点は残り、ほかはすべて新しい型。Undo 1回で戻る
// 古い歩行者用: 青がつくと、背景と人の両方の材質が替わる。古い型の欄だけ空 → 新しい型が出る
// 再生中に離れた道路を足す → 色が続く。途中で灯器が消えない
// 押しボタンを付ける → その道路だけ作り直され、灯器が出る。Press → 車用が黄になる
// 信号のある道路網で組が空 → 編集したときに、付属の組が入る
// 部品はシーンに保存されない。無効にして有効に戻す → 灯器の数が同じ
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` とUnityのテスト → 失敗0
- [ ] **手順5: 速さを測る** 信号100か所で、色を替える処理の1フレームの中央値。0.5 msを超えたら直す。角を動かす仮の表示は、前と同じ測り方で50 ms以内。どちらも `progress.md` に書く
- [ ] **手順6: コミット** `信号機を表示し、時刻に合わせて色を変える`

---

### Task 9: 欄と右クリックのメニュー

先に `unity:using-unity` の `ui` を読む。

**ファイル:**

- 作成（`Pkg/Editor/Editing/`）: `SignalPanel.cs`、`SignalText.cs`
- 変更: `Pkg/Editor/Editing/` の `JunctionPanel.cs`、`JunctionMenu.cs`、`EquipmentText.cs` と、`Pkg/Editor/RoadNetworkComponentEditor.cs`
- テスト（`Pkg/Tests/Editor/`）: `SignalPanelTests.cs`、`JunctionMenuTests.cs`、`JunctionPanelTests.cs`

**画面:** 「交差点の設備」の欄で、「止まれ」の段と「すべて自動に戻す」の間に足す。

| 段 | 出るもの |
|---|---|
| 信号機の形 | 横型、縦型 |
| 信号機の新旧 | 自動（新しい型）、新しい型、古い型。かっこの中は、今の自動の結果 |
| 青（秒） | 主とほかの2つの入力。空なら自動で、薄い字で今の値を出す |
| 黄とすべて赤（秒） | 同じ形の2つの入力 |
| 1周 | 「1周 75秒」。表示だけ |
| 夜の点滅 | 自動（あり）、あり、なし |
| 点滅の時間 | 始まりと終わりの2つの入力。「23:20」の形。空なら自動 |
| お知らせ | いつも1行分の高さを取る。下の順で、最初に当てはまるもの |

お知らせの文:

1. 入力を断ったとき: 「0より大きく600以下の秒数を入れてください」「時刻は 23:20 の形で入れてください」。次に正しく入れるまで出す。
2. 青を延ばしたとき: 「歩行者が渡れるように、ほかの青を28秒に延ばしています」
3. 近い信号があるとき: 「隣の信号まで80 mです（150 m以上が目安）」

- 信号でない交差点では、段をすべて灰色にし、お知らせに「種類を「信号」にすると使えます」と出す。夜の点滅がなしなら、時間の段だけ灰色にする。
- 入力は、Enterか、ほかの所を押したときに決まる。1回の入力がCtrl+Z 1回で戻る。断った入力は、前の値に戻す。
- 種類の下の「信号機は、次の更新で付きます」は消す。「すべて自動に戻す」は、信号の設定も戻す。
- 道路網の部品のInspectorに、「「止まれ」の標識」と並べて「信号機の新旧」（混ぜる、新しい型だけ、古い型だけ）を足す。
- 途中の横断歩道の上で右クリックしたメニューに「押しボタン式の信号を付ける」を足す。付いていれば「押しボタン式の信号を外す」。

- [ ] **手順1: 失敗するテストを書く**

```csharp
// 主の青に50 → 1周が85秒に。Undo 1回で戻る。空にする → 自動の40が薄い字で出る。全角の「５０」も受け付ける
// 「abc」「0」「-3」「601」「NaN」→ データは変わらず、理由が出て、前の値に戻る。「25:00」「12:60」「9時」も同じ。「0:00」は24として入る
// 夜の点滅なし → 時間の段が灰色。「止まれ」の交差点 → すべて灰色と理由。段の数と位置は、どの種類でも同じ
// お知らせの優先順。26 mの道路 → 2の文。80 m隣に信号 → 3の文。どちらもない → 空
// 入力の途中で欄が更新されても、書きかけの文字が消えない
// 新しい版のデータ → 使えない
// 右クリックで付ける、外す → Undo 1回で戻る。横断歩道をつかんで動かしても、押しボタンは残る
```

- [ ] **手順2: 失敗を確かめる** Unityのテスト → コンパイルエラー
- [ ] **手順3: 書く**
- [ ] **手順4: 成功を確かめる** `dotnet test --nologo` とUnityのテスト → 失敗0
- [ ] **手順5: コミット** `信号の秒数と形を欄で変えられるように`

---

### Task 10: 見本のシーンと仕上げ

**ファイル:** `UnityProject/Assets/Tools/Editor/SampleSceneBuilder.cs`、`ScenePhotographer.cs`、`UnityProject/Assets/Scenes/RoadTypes.unity`、設計書、`road_standards.md`、`progress.md`、`CLAUDE.md`

- [ ] **手順1: 見本を足す** 今ある交差点の見本に信号機が立つ。大通りの途中の横断歩道を押しボタン式にし、斜めの交差点を縦型にする。古い型は、横型と縦型を1か所ずつ、手で選んで入れる
- [ ] **手順2: 写真を撮って見る** 停止線の運転席（高さ1.2 m）、横断歩道の手前の歩道（1.6 m）、上から。十字、丁字、斜め、5本の端、近い2か所、押しボタン式。夜の点滅は、灯器がついた写真と消えた写真。灯器の向き、灯りの順、柱の場所、隠れて見えない灯器がないことを確かめる。見つけた崩れは、再現するテストを書いてから直す
- [ ] **手順3: 全部を確かめる** `dotnet test --nologo`、Unityのテスト、`bash tools/check-meta.sh` → すべて成功
- [ ] **手順4: 資料を直す** 「設計書から変える所」と、作って変わった点を設計書に写す。`progress.md` に、`RoadSignals` の使い方の例（時刻を渡す、色を読む、ボタンを押す）と見送った点を書く。`CLAUDE.md` は100行以内に収める
- [ ] **手順5: コミット** `信号の見本と資料を足す`
- [ ] **手順6: 全体をレビューする** 別のレビュー役が1回。重大なものと直したほうがよいものは、再現するテストを書いてから直す
- [ ] **手順7: Unityを操作して最低限の確認をする** 再生して1周見る、秒数を変える、縦型と古い型に変える、押しボタンを付けて外す、Ctrl+Z
- [ ] **手順8: PRを作る** 操作感は、5つ目のPRのあとにまとめて見てもらう。今回ユーザーに頼むのは、次の3つだけ

  1. 信号機の見た目と、立っている場所。
  2. 再生して、色の変わる順番と長さが自然に見えること。
  3. 夜の点滅と、押しボタン式の動き。
