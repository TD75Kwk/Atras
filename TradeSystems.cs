// 交易の3本柱 — 追加骨格 (TradePrototype.cs と併用)
// 1) 近距離ピストン防止 (表示されないデバフ)
// 2) 加工品 (産物2つ -> 加工品1つ)
// 3) 産物在庫 (港の生産/消費で在庫が日々動く)

using System;
using System.Collections.Generic;
using UnityEngine;

// ============ 1) 近距離デバフ ============
// 設計メモ:
// - デバフは「理由を表示しない」だけで、実際の売却額とUIの価格は一致させる。
//   (表示価格と入金額がズレるとバグに見えるため)
// - 貨物は「どの港で積んだか」と「実際に航行した距離」を持つ。
//   遠回りすれば距離は稼げるが、時間と船倉拘束がコストになるので悪用は割に合わない想定。
public class CargoLot
{
    public string goodId;
    public int amount;
    public string originPortId;   // 積んだ港
    public float sailedDistance;  // 積んでから実際に航行した距離 (到着時に加算)

    // 売却時の隠し係数: 基準距離未満だと売却価格が静かに下がる
    public float DistanceFactor(float fullDistance = 60f)
    {
        return Mathf.Clamp(sailedDistance / fullDistance, 0.35f, 1.0f);
        // 例: 距離15 -> 0.35 (下限), 距離30 -> 0.5, 距離60以上 -> 1.0 (デバフなし)
    }
}

// 売却価格の最終計算 (港の在庫価格 x 距離係数)。UIには最終価格だけ出す。
public static class PriceCalc
{
    public static int FinalSellPrice(int portPrice, CargoLot lot)
    {
        return Mathf.Max(1, Mathf.RoundToInt(portPrice * lot.DistanceFactor()));
    }
}

// ============ 2) 加工品システム ============
[Serializable]
public class Recipe
{
    public string outputGoodId;
    public string inputAId; public int inputAAmount;
    public string inputBId; public int inputBAmount;
    public int outputAmount = 1;
    public int fee = 0;        // 加工賃 (港の工房に払う)
    public float days = 1f;    // 加工にかかる日数

    // たたき台のレシピ例 (確定設定ではない):
    // 羊毛 x2 + 染料 x1 -> 染色毛織物 x1
    // 小麦 x2 + 塩 x1   -> 保存食 x1
    // 鉄 x1 + 木材 x2   -> 道具 x1
    // ブドウ x2 + 樽材? は入力2つの原則から外れるので入れない
}

public static class Processing
{
    // 船倉の中身に対して加工できるか判定し、実行する。
    // 倉庫は試作には入れない (ユーザーの本心は「倉庫いるか？」と否定的寄り・未決定)。
    // 加工は港で行う想定なので、原料は船倉にあるものを使う。
    public static bool TryProcess(Dictionary<string, int> inv, Recipe r, ref int gold)
    {
        if (r.inputAAmount <= 0 || r.inputBAmount <= 0 || r.outputAmount <= 0) return false;
        // 入力AとBが同じ品目のレシピでも在庫がマイナスにならないよう合計で判定する
        int needA = r.inputAAmount + (r.inputAId == r.inputBId ? r.inputBAmount : 0);
        if (inv.GetValueOrDefault(r.inputAId, 0) < needA) return false;
        if (r.inputAId != r.inputBId && inv.GetValueOrDefault(r.inputBId, 0) < r.inputBAmount) return false;
        if (gold < r.fee) return false;

        inv[r.inputAId] -= r.inputAAmount;
        inv[r.inputBId] -= r.inputBAmount;
        inv[r.outputGoodId] = inv.GetValueOrDefault(r.outputGoodId, 0) + r.outputAmount;
        gold -= r.fee;
        return true;
    }
}

// ============ 3) 産物在庫システム (産出側のみ) ============
// 訂正 (2026-12-05): 在庫は「産出都市側だけ」の話。
// - その都市が生産できる上限 + 置いておける最大値まで溜まる
// - 受け取り先 (売却先) 側では在庫計算をしない (複雑になるため)
// - プレイヤーの倉庫が作れるかどうかは検討中 (未決定) なので、ここには入れない
public class PortProducer
{
    public string goodId;
    public float producePerDay = 5f; // 1日の生産量
    public int stockMax = 200;       // この都市に置いておける最大値
}

public static class PortTick
{
    // 産出都市の1日分: 在庫が最大値未満なら生産分だけ増える。最大なら生産は止まる。
    // 買い付けで在庫が減れば、翌日から生産が再開する。それだけ。
    public static void TickOneDay(Port port, List<PortProducer> producers)
    {
        foreach (var prod in producers)
        {
            int cur = port.stock.GetValueOrDefault(prod.goodId, 0);
            if (cur >= prod.stockMax) continue; // 置き場所がないので生産停止
            int next = cur + Mathf.RoundToInt(prod.producePerDay);
            port.stock[prod.goodId] = Mathf.Min(next, prod.stockMax);
        }
        // 売却側に在庫がない帰結:
        // - 売り込むほど価格が崩れる仕組みは売却側にはない
        // - ピストン防止は柱1 (近距離デバフ) が主担当になる
        // - 買える量は産出側の在庫で自然に制限される (生産が追いつかない航路は回せない)
    }
}
