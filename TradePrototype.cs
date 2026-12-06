// 交易・船舶システム試作 — 最小コード骨格 (Unity / C#)
// 使い方: 空の GameObject に TradeGame を付ける。まずコンソールでループが回るか確認し、
// 動いたら UI や 3D 表示を後付けする。表示とロジックを分けるのがポイント。

using System;
using System.Collections.Generic;
using UnityEngine;

// ---------- 品目 ----------
[Serializable]
public class Good
{
    public string id;        // "grain"
    public string displayName; // "小麦"
    public int basePrice;    // 基準価格
    public Good(string id, string name, int basePrice)
    { this.id = id; this.displayName = name; this.basePrice = basePrice; }
}

// ---------- 港 ----------
public class Port
{
    public string id;
    public string displayName;
    public Vector2 position; // 固定マップ上の座標 (km相当でもマップ単位でも可)
    // 品目id -> 在庫量 (産出側だけのもの。買える量の制限)
    public Dictionary<string, int> stock = new();
    // 品目id -> この港での固定価格 (品目×港で決める。市場価格は基本変動しない)
    public Dictionary<string, int> price = new();
    // この港が産出する品目の生産設定 (柱3: 生産上限・在庫最大値)。
    // 空なら生産は起きない。どの港が何をどれだけ作るかは未決定なので、
    // 試作の初期港にはまだ入れていない (入れるだけで日次で在庫が溜まる)。
    public List<PortProducer> producers = new();

    // 2026-12-06決定に合わせた価格: 在庫量では価格は動かない。
    // 売却側では在庫計算をしないので、売ってもこの価格は変わらない。
    public int GetPrice(Good good)
    {
        return price.GetValueOrDefault(good.id, good.basePrice);
    }
}

// ---------- 船 ----------
public class Ship
{
    public string displayName;
    public int cargoCapacity = 50; // 総量
    public float speed = 20f;      // マップ単位 / 日
    public Port currentPort;       // null なら航行中
    public Port destination;
    public float arrivalDay;       // 到着するゲーム内日数
    public Voyage activeVoyage;    // 設定されていれば周遊航路中。null なら単独の1区間だけ運航
    public float currentLegDistance; // 航行中の区間の距離。到着時に積荷ロットへ加算する
    public Dictionary<string, int> cargo = new();
    // 積荷ロット (柱1: 近距離デバフ用に積出港と実航行距離を持つ)。
    // cargo は品目ごとの合計で、lots の合計と常に一致させる。
    public List<CargoLot> lots = new();

    public int CargoUsed()
    {
        int t = 0; foreach (var v in cargo.Values) t += v; return t;
    }
    public int CargoFree() => cargoCapacity - CargoUsed();
}

// ---------- ゲーム本体 (最小ループ) ----------
public class TradeGame : MonoBehaviour
{
    public float day = 0f;         // ゲーム内時間 (日)
    public int gold = 1000;
    public List<Good> goods = new();
    public List<Port> ports = new();
    public Ship ship;
    // コンスタンティノープル物語 (1410開始・1420戦争イベント・1450終結)。
    // 日次で Tick する。寄付先・しきい値・産物の内訳は未決定のまま
    // (ConstantinopleStory.cs の仮値・未決定の注記を参照)。
    public ConstantinopleStory story = new();
    int lastTickDay = 0; // 生産・物語を進めた最後の日

    void Start()
    {
        goods.Add(new Good("grain", "小麦", 10));
        goods.Add(new Good("wine", "ワイン", 25));
        goods.Add(new Good("cloth", "毛織物", 40));
        goods.Add(new Good("spice", "香辛料", 120));

        // 固定価格の例: ヴェネツィアでは香辛料が安く、ロンドンでは高い。
        // 価格は品目×港で固定 (在庫では動かない)。在庫は買える量の制限だけ。
        ports.Add(MakePort("venice", "ヴェネツィア", new Vector2(80, 20),
            new() { ["grain"] = 20, ["wine"] = 50, ["cloth"] = 40, ["spice"] = 100 },
            new() { ["grain"] = 14, ["wine"] = 25, ["cloth"] = 40, ["spice"] = 80 }));
        ports.Add(MakePort("london", "ロンドン", new Vector2(10, 80),
            new() { ["grain"] = 50, ["wine"] = 10, ["cloth"] = 100, ["spice"] = 5 },
            new() { ["grain"] = 10, ["wine"] = 35, ["cloth"] = 30, ["spice"] = 180 }));
        ports.Add(MakePort("bordeaux", "ボルドー", new Vector2(25, 45),
            new() { ["grain"] = 40, ["wine"] = 100, ["cloth"] = 20, ["spice"] = 10 },
            new() { ["grain"] = 12, ["wine"] = 15, ["cloth"] = 45, ["spice"] = 160 }));

        ship = new Ship { displayName = "試作船1号", currentPort = ports[0] };

        // 検証例: ヴェネツィアで香辛料を買って、ロンドン -> ボルドーと周遊する
        Buy(ship, ports[0], goods[3], 10);
        SetVoyage(ship, new Voyage { itinerary = new() { ports[1], ports[2] } });
    }

    Port MakePort(string id, string name, Vector2 pos, Dictionary<string, int> stock, Dictionary<string, int> price)
    {
        var p = new Port { id = id, displayName = name, position = pos };
        foreach (var kv in stock) { p.stock[kv.Key] = kv.Value; }
        foreach (var kv in price) { p.price[kv.Key] = kv.Value; }
        return p;
    }

    public bool Buy(Ship s, Port p, Good g, int amount)
    {
        if (s.currentPort != p) { Debug.Log($"{p.displayName}にいないので買えない"); return false; }
        // 負の数量や船倉超過で amount が負になると、所持金が増える逆転が起きるので下限0で止める
        amount = Mathf.Max(0, Mathf.Min(amount, p.stock.GetValueOrDefault(g.id, 0), s.CargoFree()));
        if (amount == 0) { Debug.Log($"{p.displayName}で{g.displayName}は買えなかった (在庫不足か船倉満杯)"); return false; }
        int cost = p.GetPrice(g) * amount; // 固定価格。買う量で単価は変わらない
        if (gold < cost) { Debug.Log("所持金不足"); return false; }
        gold -= cost;
        p.stock[g.id] -= amount; // 産出側の在庫だけ減る
        s.cargo[g.id] = s.cargo.GetValueOrDefault(g.id, 0) + amount;
        // 近距離デバフ用ロット。同じ港で積んだ未航行ロットがあれば合流させる
        var lot = s.lots.Find(l => l.goodId == g.id && l.originPortId == p.id && l.sailedDistance == 0f);
        if (lot != null) lot.amount += amount;
        else s.lots.Add(new CargoLot { goodId = g.id, amount = amount, originPortId = p.id, sailedDistance = 0f });
        Debug.Log($"{p.displayName}で{g.displayName} x{amount} 購入 / 計{cost} / 残金{gold}");
        return true;
    }

    public bool Sell(Ship s, Port p, Good g, int amount)
    {
        if (s.currentPort != p) { Debug.Log($"{p.displayName}にいないので売れない"); return false; }
        // 負の数量で積荷が増える逆転を防ぐ
        amount = Mathf.Max(0, Mathf.Min(amount, s.cargo.GetValueOrDefault(g.id, 0)));
        if (amount == 0) { Debug.Log($"{p.displayName}で売る{g.displayName}がない"); return false; }
        // 柱1: 近距離デバフ。ロットごとに実航行距離で売却単価が静かに下がる
        // (TradeSystems.cs の PriceCalc。基準距離60・下限0.35は仮値のまま)。
        // 理由のラベルは出さないが、試作の確認用に係数だけログへ出す。
        // ロットに載っていない積荷 (加工品など、接続は未決定) は係数1で売る。
        int remaining = amount, gain = 0;
        float factorShown = 1f;
        for (int i = 0; i < s.lots.Count && remaining > 0;)
        {
            var lot = s.lots[i];
            if (lot.goodId != g.id) { i++; continue; }
            int take = Mathf.Min(remaining, lot.amount);
            gain += PriceCalc.FinalSellPrice(p.GetPrice(g), lot) * take;
            factorShown = lot.DistanceFactor();
            lot.amount -= take; remaining -= take;
            if (lot.amount == 0) s.lots.RemoveAt(i); else i++;
        }
        if (remaining > 0) gain += p.GetPrice(g) * remaining;
        gold += gain;
        s.cargo[g.id] -= amount;
        // 注意: 売っても p.stock は増やさない。売却先の在庫で価格が崩れる仕組みはない。
        Debug.Log($"{p.displayName}で{g.displayName} x{amount} 売却 / 計{gain} / 残金{gold} (距離係数{factorShown:F2})");
        return true;
    }

    public void Depart(Ship s, Port to)
    {
        if (s.currentPort == null) return;
        float dist = Vector2.Distance(s.currentPort.position, to.position);
        s.currentLegDistance = dist;
        s.arrivalDay = day + dist / s.speed;
        s.destination = to;
        Debug.Log($"{s.currentPort.displayName}出航 -> {to.displayName} / 到着予定 {s.arrivalDay:F1}日目");
        s.currentPort = null;
    }

    // 周遊航路を設定して出航する。行程表の最初の港へ向かう。
    // 航路なしで1区間だけ動かしたいときは従来通り Depart を使う。
    public void SetVoyage(Ship s, Voyage v)
    {
        s.activeVoyage = v;
        if (s.currentPort != null && v.HasNext) Depart(s, v.NextPort);
    }

    // 航路の次の区間へ出航する。行程表が終わっていれば何もしない。
    public void DepartNextLeg(Ship s)
    {
        if (s.activeVoyage == null || !s.activeVoyage.HasNext) return;
        Depart(s, s.activeVoyage.NextPort);
    }

    // 1420年イベント後の寄付。寄付先を両方から選べるかは未決定なので、
    // ここでは総額だけを記録する今の形のまま (ConstantinopleStory.cs 参照)。
    public bool Donate(int amount) => story.donation.Donate(amount, ref gold);

    void Update()
    {
        day += Time.deltaTime; // 試作用: 1秒 = 1日。後で速度倍率を付ける
        // 日が替わるごとに、産出側の生産 (柱3) と物語イベントを1日分進める
        while (Mathf.FloorToInt(day) > lastTickDay)
        {
            lastTickDay++;
            foreach (var p in ports) PortTick.TickOneDay(p, p.producers);
            story.Tick(day);
        }
        if (ship.currentPort == null && ship.destination != null && day >= ship.arrivalDay)
        {
            // 実航行距離を積荷ロットへ加算 (柱1の距離係数の材料)
            foreach (var lot in ship.lots) lot.sailedDistance += ship.currentLegDistance;
            ship.currentLegDistance = 0f;
            ship.currentPort = ship.destination; ship.destination = null;
            Debug.Log($"{ship.currentPort.displayName}に到着 ({day:F1}日目)");
            // 周遊航路中なら行程表を進め、次の港があればそのまま出航する。
            // 行程表が終われば航路を外し、検証例として積荷を売る。
            ship.activeVoyage?.ArrivedAt(ship.currentPort);
            if (ship.activeVoyage != null && ship.activeVoyage.HasNext)
            {
                DepartNextLeg(ship);
            }
            else
            {
                ship.activeVoyage = null;
                Sell(ship, ship.currentPort, goods[3], 10); // 検証例: 着いたら売る
            }
        }
    }
}
