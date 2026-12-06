// 船舶システム試作 (2026-12-06 ユーザー設計をコード化)
// TradePrototype.cs の Ship と併用する。TradeGame.SetVoyage / DepartNextLeg が
// このファイルの Voyage (行程表) に沿って次の港へ進む。単独の1区間だけなら Depart を使う。
// 前提 (ユーザー決定):
// - 初期は小・中・大のコグ船のみ。カラベル船とキャラック船は各一型、時間経過で解放。
// - それ以外の船は造船所の買取イベント経由で自前開発／造船業ができる「構想」段階。
// - 基本は1隻単位で運航。増えすぎたら船団規模に拡張し、後半向けに規模も調整可能。
// - 積み込み・積み下ろしだけでなく、複数都市を回れる (周遊航路)。

using System;
using System.Collections.Generic;
using UnityEngine;

// ---------- 船種 ----------
[Serializable]
public class ShipType
{
    public string id;            // "cog_small" など
    public string displayName;   // "小型コグ船"
    public int cargoCapacity;
    public float speed;          // マップ単位 / 日
    public int unlockYear = 1410; // この年以降に解放。1410 = ゲーム開始時から使える

    public ShipType(string id, string name, int capacity, float speed, int unlockYear = 1410)
    {
        this.id = id; this.displayName = name;
        this.cargoCapacity = capacity; this.speed = speed;
        this.unlockYear = unlockYear;
    }
}

public static class ShipTypes
{
    // 解放年は仮値・未決定。ユーザーが決めたのは「時間経過で解放」までで、
    // カラベル／キャラックが何年に出るかはまだ決まっていない。
    // 1410年開始・1450年終結の40年間に収まるよう、ここだけ変えれば調整できる。
    public static readonly List<ShipType> All = new()
    {
        new ShipType("cog_small", "小型コグ船", 30, 18f, 1410),
        new ShipType("cog_medium", "中型コグ船", 50, 20f, 1410),
        new ShipType("cog_large", "大型コグ船", 80, 16f, 1410),
        new ShipType("caravel", "カラベル船", 60, 28f, 1430), // 仮値: 後半に解放
        new ShipType("carrack", "キャラック船", 120, 18f, 1440), // 仮値: 終盤に解放
    };

    // その年に使える船種だけ返す
    public static List<ShipType> UnlockedInYear(int year)
    {
        var list = new List<ShipType>();
        foreach (var t in All)
            if (year >= t.unlockYear) list.Add(t);
        return list;
    }
}

// ---------- 周遊航路 ----------
// 1隻が「港A -> 港B -> 港C -> ...」と回るための行程表。
// 加工品の原料を離れた2都市で集める、という遊びはこの行程表があって成立する。
// 近距離デバフ (TradeSystems.cs の CargoLot) との関係:
// 行程表で遠回りすれば航行距離は稼げるが、時間と船倉拘束がコストになるため割に合わない想定。
public class Voyage
{
    public List<Port> itinerary = new(); // 回る港の順番
    public int nextIndex = 0;            // 次に向かう港の番号

    public bool HasNext => nextIndex < itinerary.Count;
    public Port NextPort => HasNext ? itinerary[nextIndex] : null;

    // その港に着いたら呼ぶ。次の港があればそこへ、なければ航路終了。
    public void ArrivedAt(Port port)
    {
        if (HasNext && itinerary[nextIndex] == port) nextIndex++;
    }
}

// ---------- 船団 (後半向けの拡張フック) ----------
// 基本は1隻単位。船が増えすぎたらこの Fleet に入れて、
// 「船団としてまとめて動かす／規模を調整する」ための器だけ用意しておく。
// 中身の挙動 (船団でまとめて航行するか、1隻ずつか) は未決定。
public class Fleet
{
    public string displayName = "船団";
    public List<Ship> ships = new();
    public int maxShips = 5; // 後半向けに調整可能にするための上限 (仮値)

    public bool AddShip(Ship ship)
    {
        if (ships.Count >= maxShips) return false;
        ships.Add(ship);
        return true;
    }
}

// ---------- 造船所の買取イベント (構想段階のフック) ----------
// ユーザー設計: 道中で造船所の買取イベントを起こし、
// 自分で船を開発したり造船業を行ったりできるようにする「構想」。
// イベントの発生条件・買取価格・開発できる船の内容は未決定なので、
// ここでは「イベントが起きたら何を渡すか」の形だけ置く。
[Serializable]
public class ShipyardBuyoutEvent
{
    public string shipyardPortId; // どの港の造船所か
    public int buyoutCost;        // 買取にかかる金額 (仮値・未決定)
    public bool accepted;         // プレイヤーが買取を受け入れたか

    // 買取後は、その造船所で ShipTypes.All にない船種を開発できる、という想定。
    // 開発できる船種のリスト自体は未決定。
}
