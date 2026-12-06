// 名産品 + 利ザヤの値付け (提案実装・未決定の案をコードで検証するための骨格)
// 前提: 市場価格は固定。変動はイベント例外のみ。

using System.Collections.Generic;
using UnityEngine;

// 品目ごとの「値付けの効き方」= 差別化の軸
public class GoodTradeProfile
{
    public string goodId;
    public float elasticity = 1.0f; // 低いほど値上げしても売れる (必需品 0.4 / 贅沢品 1.6 が目安)
    public bool isProcessed;        // 加工品は弾力性を下げる補正をかける
}

// 都市の名産品: 関連商品の買取価格が上がり、値付けも効きやすくなる
public class CitySpecialty
{
    public string cityId;
    public HashSet<string> relatedGoodIds = new(); // 名産品に関連する商品
    public float buybackBonus = 1.3f;              // 買取価格 x1.3
    public float elasticityBonus = 0.5f;           // 関連商品は弾力性が半分になる (高く付けても売れる)
}

public static class MarginTrade
{
    // その都市での買取価格 (名産品ボーナス込み)。
    // 2026-12-06 ユーザー決定の基本ルール: 同じ産物を産出する都市では、
    // その産物の買取価格はもともと利益が出ない水準に置く (価格表側で決める)。
    // だからここでは「買取価格を販売価格未満にクランプする」ような例外処理はしない。
    // 名産品ボーナスが本当に効くのは、その都市では産出しないけど
    // 高く評価する品を持ち込んだとき、という形になる。
    // producesHere: その都市がこの商品を産出しているか (価格表と連動して決める)。
    public static int BuybackPrice(int baseBuyback, CitySpecialty spec, string goodId, bool producesHere)
    {
        int price = baseBuyback;
        // 産出都市ではボーナスを付けない。買取価格そのものが
        // 利益の出ない水準なので、同じ都市で買って即売るループは成立しない。
        if (!producesHere && spec != null && spec.relatedGoodIds.Contains(goodId))
            price = Mathf.RoundToInt(price * spec.buybackBonus);
        return price;
    }

    // プレイヤーの値付け: markup=1.0 が標準価格。上げると単価↑、1日に売れる量↓
    // 戻り値: その日に売れる個数
    public static int SellablePerDay(
        int baseDemandPerDay,          // その港のその品目の1日需要 (在庫ではない、需要量だけの固定値)
        float markup,                  // プレイヤーが決める倍率 (例 0.8〜1.5)
        GoodTradeProfile profile,
        CitySpecialty spec)
    {
        if (markup <= 0f || baseDemandPerDay <= 0) return 0; // 0以下の倍率は割り算が壊れる
        float elasticity = profile.elasticity;
        if (profile.isProcessed) elasticity *= 0.7f; // 加工品は値付けが効きやすい
        if (spec != null && spec.relatedGoodIds.Contains(profile.goodId))
            elasticity *= spec.elasticityBonus;      // 名産品都市ではさらによく売れる

        float amount = baseDemandPerDay / Mathf.Pow(markup, elasticity);
        return Mathf.Max(0, Mathf.FloorToInt(amount));
    }

    // 使い方のイメージ:
    // - 小麦 (必需品, 弾力性0.4): markup 1.5 でも需要はあまり減らない -> 薄利多売の逆、値上げが正解になりやすい
    // - 香辛料 (贅沢品, 弾力性1.6): markup 1.5 で需要が激減 -> 標準価格で素早く売り切る方が得
    // - ただし香辛料の名産品都市では弾力性が下がるので、そこでは強気の値付けが正解になる
    // => 「どの商品を、どの都市で、どれだけ強気に売るか」で商品ごとの差別化になる
}
