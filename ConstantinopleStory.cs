// コンスタンティノープル物語イベント — 試作骨格 (2026-12-06 ユーザー設計をコード化)
// TradePrototype.cs / TradeSystems.cs と併用する。仕様は trade-prototype.md の
// 「時代設定とメインストーリー」節と同じ。ユーザー決定だけをコードにし、
// 未決定の点は仮値・未決定と明記してある (勝手に決めないこと)。
//
// ユーザー決定 (2026-12-05 ゲーム開発チャット):
// - 開始は1410年ごろ。メインストーリーはコンスタンティノープルをめぐる
//   オスマンとビザンツの争い。
// - コンスタンティノープル中央市場は特別枠で、香辛料とシルクロード系の産物を
//   複数種類取り扱う。当初はおおむね 1:1 の拮抗状態。
// - 1420年ごろの戦争イベントで寄付システムが開く。寄付した資金の量次第で
//   戦争の行末が変わる。
// - 1450年ごろに終結イベント。戦争の結果として、勝った側の産物の供給量が増える。
// - 供給量の増加は価格ではなく生産側の話 (TradeSystems.cs の PortProducer の
//   生産上限・在庫最大値を増やす) なので、「市場価格は基本変動なし」という
//   原則は壊れない。寄付は交易で稼いだ資金の使い道 (マネーシンク) にもなる。
//
// 未決定 (このファイルでは決めない):
// - 寄付先はビザンツとオスマンの両方から選べるのか、片方に寄せる形なのか。
// - 寄付額といくらのときにどう結末が変わるか (しきい値)。
// - どの産物がどちらの側のものか (香辛料・シルクロード系の内訳)。
// - 供給量がどれだけ増えるか (倍率は仮値)。
// - 寄付が少なかった場合・拮抗した場合の扱い。

using System;
using System.Collections.Generic;
using UnityEngine;

// ---------- コンスタンティノープル中央市場 ----------
// 特別枠: 香辛料とシルクロード系の産物を複数種類扱う。他の港の品目表とは別枠。
public class ConstantinopleCentralMarket
{
    public string portId = "constantinople";
    // 扱う産物の id。どの品がオスマン側・ビザンツ側かは未決定なので、
    // ここでは「香辛料系」「シルクロード系」の枠だけ置き、中身はユーザーが決める。
    public List<string> spiceGoods = new();     // 例: 香辛料の各種類 (未決定)
    public List<string> silkRoadGoods = new();  // 例: シルクロード系の各種類 (未決定)

    // 当初の拮抗状態 1:1。0.5 = オスマン側の取り分が半分。
    public float ottomanShare = 0.5f;
    public float byzantineShare = 0.5f;
}

// ---------- 1420年ごろ: 戦争イベントと寄付 ----------
// 寄付の総額だけを記録する形にしておく。寄付先を両方から選べる形にするかは
// 未決定なので、側ごとの合計にはまだ分けていない。決まったらここを割る。
public class WarDonation
{
    public int totalDonated = 0;   // これまでに寄付した資金の合計
    public bool eventOpened = false; // 1420年イベントが開いたか

    // 仮値・未決定: この額以上寄付すると戦争の結末が変わる、という境目。
    // ユーザーが決めたのは「寄付額次第で結末が変わる」までで、額は未定。
    public const int outcomeThreshold = 5000;

    public bool Donate(int amount, ref int gold)
    {
        if (!eventOpened) return false; // 1420年イベント前は寄付できない
        if (amount <= 0 || gold < amount) return false;
        gold -= amount;
        totalDonated += amount;
        return true;
    }
}

// ---------- 戦争の結末 ----------
// ユーザー決定は「どちらかの産物の供給量が増える」まで。拮抗・低寄付時の扱いは未決定。
public enum WarOutcome
{
    Undecided,
    ByzantineVictory, // ビザンツ側の産物の供給量が増える
    OttomanVictory,   // オスマン側の産物の供給量が増える
}

// ---------- 1450年ごろ: 終結イベント ----------
// 勝った側の産物について、産出都市の生産上限と在庫最大値を増やす。
// 増加幅は仮値・未決定 (ユーザーが決めたのは「供給量が増える」まで)。
public static class WarConclusion
{
    public const float supplyIncrease = 1.5f; // 仮値: 生産量・在庫最大値 x1.5

    public static WarOutcome Resolve(WarDonation donation)
    {
        // 仮の判定: しきい値以上寄付すればビザンツ勝利、未満ならオスマン勝利。
        // これは骨格を通すための仮置きで、決定ではない。
        // 寄付先が両方選べる形になったら、側ごとの合計で比べる形に変える。
        if (donation.totalDonated >= WarDonation.outcomeThreshold)
            return WarOutcome.ByzantineVictory;
        return WarOutcome.OttomanVictory;
    }

    // 勝った側の産物リスト (ottomanGoods / byzantineGoods はユーザーが決める。
    // 決まるまでは空のままにしておくこと) の生産者だけ供給を増やす。
    public static void ApplyOutcome(
        WarOutcome outcome,
        List<string> ottomanGoods,
        List<string> byzantineGoods,
        List<PortProducer> producers)
    {
        List<string> winningGoods = outcome switch
        {
            WarOutcome.ByzantineVictory => byzantineGoods,
            WarOutcome.OttomanVictory => ottomanGoods,
            _ => null,
        };
        if (winningGoods == null) return;
        foreach (var prod in producers)
        {
            if (!winningGoods.Contains(prod.goodId)) continue;
            prod.producePerDay *= supplyIncrease;
            prod.stockMax = Mathf.RoundToInt(prod.stockMax * supplyIncrease);
        }
    }
}

// ---------- 物語の時間軸 ----------
// 1410年開始・1420年戦争イベント・1450年終結、という3点だけを管理する。
// 1年 = 365日換算は仮定 (TradeGame の day は日数)。年数の数え方は後で調整できる。
public class ConstantinopleStory
{
    public const int startYear = 1410;
    public const int warEventYear = 1420;
    public const int conclusionYear = 1450;

    public WarDonation donation = new();
    public WarOutcome outcome = WarOutcome.Undecided;
    public bool concluded = false;

    public int CurrentYear(float day) => startYear + Mathf.FloorToInt(day / 365f);

    // 毎日のチェックで呼ぶ。1420年になったら寄付イベントを開く。
    public void Tick(float day)
    {
        int year = CurrentYear(day);
        if (!donation.eventOpened && year >= warEventYear)
            donation.eventOpened = true;
        if (!concluded && year >= conclusionYear)
        {
            outcome = WarConclusion.Resolve(donation);
            concluded = true;
            // ApplyOutcome はここでは呼ばない。勝った側の産物リストと
            // 各港の PortProducer が決まってから、呼び出し側で呼ぶ。
        }
    }
}
