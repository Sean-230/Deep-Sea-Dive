using System.Collections;
using System.Linq;
using DeepSeaDive.Game;
using DeepSeaDive.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// Rowan's game: buying, expeditions, the ferry board, selling, days, death, the quota both ways and the first Fragment.
// Headless: -executeMethod GameVerify.RunCycle -gameOut <folder>
public static partial class GameVerify
{
    public static void RunCycle()
    {
        SessionState.SetBool(Flag + ".cycle", true);
        Run();
    }

    static int JunkInWorld(int map) => game.World.GetComponentsInChildren<WorldItem>().Count(w => w.data.junk && w.origin == map && !game.inventory.cargo.Contains(w));

    static IEnumerator Stand(PointId id)
    {
        var at = Point(id);
        game.player.Place(at.position + Vector3.up * 0.05f, at.eulerAngles.y);
        yield return Wait(5);
    }

    static IEnumerator Sail(int map)
    {
        yield return Stand(PointId.TerminalMap);
        yield return Press(Key.E);
        var card = ui.View<MapView>().cards[map];
        Check(card.unlocked && card.go.gameObject.activeInHierarchy && card.go.IsInteractable(), "map " + map + " can be chosen");
        card.go.onClick.Invoke();
        yield return Wait(3);
        var board = Point(PointId.BoardFerry);
        game.player.Place(board.position + Vector3.up * 0.05f, board.eulerAngles.y);
        yield return Wait(4);
        yield return Press(Key.E);
        yield return Until(() => game.Diving && !game.Revealing, "arrived at map " + map, game.data.travelSeconds + GameDirector.RevealSeconds + 5);
        yield return Seconds(1);
    }

    static IEnumerator HeadHome()
    {
        yield return Stand(PointId.ChartTable);
        yield return Press(Key.E);
        Check(ui.Current == UIScreenId.FerryBoard && game.Chart.Shown, "E at the chart table opens the ferry board and the chart");
    }

    static WorldItem Junk() => game.World.GetComponentsInChildren<WorldItem>()
        .Where(w => w.data.junk && w.data.id != "junk_pipa_besi" && !game.inventory.cargo.Contains(w) && !game.inventory.Carried.Contains(w))
        .OrderBy(w => Vector3.Distance(w.transform.position, game.SafeCenter)).First();

    static IEnumerator CycleChecks()
    {
        yield return Setup();
        yield return Button("Tutorial");
        yield return Pause("Skip Tutorial");
        yield return Story(null);
        yield return Rowan("after Skip Tutorial");
        var cards = ui.View<MapView>().cards;
        Check(ui.day == 1 && ui.cycle == 1 && ui.quota == 450 && ui.sold == 0 && ui.totalTrash == 0 && cards[0].unlocked && cards.Skip(1).All(c => !c.unlocked),
            "Rowan's first day: cycle 1, quota 450, only Plastic Cove open");

        Note("shop");
        yield return Stand(PointId.TerminalShop);
        yield return Press(Key.E);
        var shop = ui.View<ShopView>();
        shop.entries.First(e => e.name == "Harpoon Gun").card.button.onClick.Invoke();
        shop.entries.First(e => e.name == "Dive Knife").card.button.onClick.Invoke();
        yield return Wait(2);
        Check(ui.money == 20 && game.rack.Count == 1, "a knife for 80; the harpoon needs Shop 2: " + ui.money);
        yield return Press(Key.Escape);

        Note("day 1: Plastic Cove");
        yield return Sail(0);
        int loose = JunkInWorld(0), boxed = game.Containers.Sum(b => b.contents.Count);
        Check(game.Containers.Count >= 3 && game.Containers.Count <= 5 && boxed >= game.Containers.Count && boxed <= 9 && loose + boxed == 19,
            $"{game.Containers.Count} containers hold {boxed} pieces, {loose} lie loose (19 in all, at most 9 inside)");
        Check(game.Enemies.Count == 9 && Mathf.Approximately(game.Clock, GameDirector.DaySeconds) == false && game.Clock > GameDirector.DaySeconds - 30,
            $"9 creatures (GDD 17.4), the day clock runs ({game.Enemies.Count}, {game.Clock:0})");
        yield return Shot("cycle_arrive");
        yield return Stand(PointId.GearRack);
        yield return Press(Key.E);
        Check(game.inventory.Carried.Any(i => i.data.id == "weapon_pisau") && game.rack.Count == 0, "knife from the rack");
        game.vitals.oxygen = 0.5f;
        yield return Stand(PointId.RefillRack);
        Mark();
        Check(Prompt == "Press [E] to refill your tank (25 Credits)", "refill costs 25: " + Prompt);
        yield return Press(Key.E);
        Check(game.vitals.oxygen < 0.6f && ui.money == 20, "20 Credits is not enough");
        yield return Press(Key.K);
        yield return Press(Key.E);
        Check(game.vitals.oxygen == 1 && ui.money == 495, "refilled for 25: " + ui.money);
        var junk = Junk();
        int price = (int)System.Math.Round(junk.data.price * 0.65f, System.MidpointRounding.AwayFromZero);
        game.inventory.PickUp(junk);
        yield return Stand(PointId.CargoArea);
        yield return Press(Key.G);
        Check(game.inventory.cargo.Contains(junk) && ui.totalTrash == 1, "stored in the cargo");
        yield return Features();
        yield return HeadHome();
        yield return Shot("cycle_chart");
        yield return Button(UIStrings.HeadBack);
        yield return AnswerHeadBack();
        Check(ui.Current == UIScreenId.DaySummary && heard.Contains("sfx_tombol_pulang") && !game.World, "Head Back: day summary");
        Check(ui.View<SummaryView>().brought.childCount == 1 && game.hold.Count == 1 && game.rack.Count == 1, "one piece brought back; the knife is back on the rack");
        yield return Shot("cycle_summary");
        yield return Button("Continue");
        yield return Seconds(1);
        Check(ui.day == 2 && game.World && !game.Diving && messages.Contains("Day 2/3"), "day 2 on the island");

        Note("selling");
        yield return Stand(PointId.TerminalSell);
        yield return Press(Key.E);
        Check(ui.View<SellView>().content.childCount == 1, "the cargo is listed");
        yield return Shot("cycle_sell_before");
        ui.Do(UIAction.SellOne, 0);
        yield return Wait(2);
        Check(ui.money == 495 + price && ui.sold == price && game.hold.Count == 0 && ui.View<SellView>().factBox.activeSelf && heard.Contains("sfx_jual"),
            $"sold for {price} (base x 0.65) with its fact: {ui.money}, quota {ui.sold}");
        yield return Shot("cycle_sell_after");
        yield return Press(Key.Escape);

        Note("day 2: Dead Reef, time runs out in the water");
        yield return Press(Key.K);
        yield return Stand(PointId.TerminalMap);
        yield return Press(Key.E);
        int before = ui.money;
        ui.Do(UIAction.UnlockMap, 1);
        yield return Wait(2);
        Check(cards[1].unlocked && ui.money == before - 700, "Dead Reef bought for 700");
        yield return Press(Key.Escape);
        yield return Sail(1);
        Check(JunkInWorld(1) + game.Containers.Sum(b => b.contents.Count) == 15 && game.Enemies.Count == 9, "15 pieces of junk and 9 creatures on the Dead Reef");
        game.inventory.PickUp(Junk());
        var dive = Point(PointId.DivePoint);
        game.player.Place(dive.position + dive.forward * 3 + Vector3.down * 2, dive.eulerAngles.y);
        yield return Seconds(1);
        Mark();
        keepClock = false;
        game.Clock = 61;
        yield return Seconds(1.5f);
        Check(messages.Contains(UIStrings.ReturnToShip) && heard.Contains("sfx_feri_peringatan"), "6 PM warning: return to the ship");
        game.Clock = 31;
        yield return Seconds(1.5f);
        Check(messages.Contains(UIStrings.ThirtySeconds), "thirty-second warning");
        game.Clock = 0.5f;
        yield return Until(() => game.FerryLeft && game.player.Swimming, "7 PM: the ferry departs while the diver still controls their swim", 3);
        yield return Until(() => ui.Current == UIScreenId.DaySummary, "the missed ferry ends the day after the final swim", 18);
        Check(ui.View<SummaryView>().lost.childCount == 1 && ui.View<SummaryView>().brought.childCount == 0 && game.hold.Count == 0, "the junk in hand is lost");
        yield return Button("Continue");
        yield return Seconds(1);

        Note("day 3: death");
        yield return Sail(0);
        game.inventory.PickUp(Junk());
        float hpMax = game.vitals.maxHp;
        game.vitals.Hit(500);
        yield return Seconds(1);
        Check(game.player.transform.position.y > 0 && game.vitals.hp == hpMax && !game.inventory.Carried.Any() && game.Clock < GameDirector.DaySeconds - GameDirector.DeathCost + 5
            && messages.Contains(UIStrings.Died), $"died: back on deck, hands empty, a minute gone ({game.Clock:0})");
        yield return Seconds(1);       // past the moment of immunity after a hit
        game.Clock = 50;
        game.vitals.Hit(500);
        yield return Until(() => ui.Current == UIScreenId.DaySummary, "dying with under a minute left ends the day", 4);
        keepClock = true;
        Check(ui.View<SummaryView>().lost.childCount == 1, "the junk lost in the first death is listed");
        yield return Button("Continue");
        yield return Seconds(1);
        Check(ui.day == 3 && ui.quotaDue, "after day 3 the quota is due");
        yield return Stand(PointId.TerminalMap);
        yield return Press(Key.E);
        Check(!cards[0].go.IsInteractable() && ui.View<MapView>().submit.IsInteractable(), "maps closed, Submit Quota open");
        yield return Shot("cycle_submit");

        Note("quota failed");
        Mark();
        ui.Do(UIAction.SubmitQuota);
        ui.Do(UIAction.ConfirmYes);
        yield return Seconds(2);
        Check(heard.Contains("sfx_alarm") && game.Doom > 0, "the alarm sounds");
        yield return Shot("cycle_alarm");
        yield return Until(() => heard.Contains("sfx_ledakan"), "the station explodes", 7);
        yield return Wait(4);
        yield return Shot("cycle_explosion");
        yield return Until(() => ui.Current == UIScreenId.GameOver, "Game Over", 8);
        Check(!game.World, "nothing left of the world");
        yield return Wait(3);
        yield return Shot("cycle_gameover");
        yield return Button(UIStrings.TryAgain);
        yield return Story(null);
        yield return Rowan("after Try Again");
        Check(ui.day == 1 && ui.cycle == 1 && ui.sold == 0 && ui.totalTrash == 0 && game.hold.Count == 0 && !cards[1].unlocked, "Try Again starts over");

        Note("quota met");
        ui.SetQuota(450, 450);
        ui.SetDay(3, 1, true);
        ui.Do(UIAction.SubmitQuota);
        ui.Do(UIAction.ConfirmYes);
        yield return Seconds(1);
        Check(ui.cycle == 2 && ui.day == 1 && ui.quota == 600 && ui.sold == 0 && !ui.quotaDue && heard.Contains("sfx_kuota_lolos")
            && Radio(Voss(UIStrings.QuotaMet)), "quota met: cycle 2, quota 600");

        Note("the first Ocean Fragment");
        game.ForceFragment();
        yield return Sail(0);
        var fragment = game.Fragment;
        Check(fragment && Flat(fragment.transform.position, game.SafeCenter) > 36, "a Fragment lies far out on the map");
        dive = Point(PointId.DivePoint);       // this world's ferry
        game.player.Place(dive.position + dive.forward * 3 + Vector3.down * 2, dive.eulerAngles.y);
        yield return Seconds(1);
        Mark();
        yield return Climb();
        yield return Seconds(1);
        Check(messages.Contains(UIStrings.UnknownSignal) && heard.Contains("sfx_radar_peringatan") && Radio(Voss(UIStrings.RadioSignal)), "back on board the radar finds the signal");
        game.player.Place(fragment.transform.position + Vector3.up * 0.3f, 0);
        yield return Wait(3);
        game.inventory.PickUp(fragment);
        yield return Seconds(1);
        Check(game.swarm.Active && game.swarm.Small && game.swarm.Left == 5 && messages.Contains(UIStrings.SomethingComing), "five mutant fish come");
        yield return Seconds(4);
        Check(game.vitals.hp < game.vitals.maxHp && game.vitals.hp > 0, $"they bite but do not kill quickly ({game.vitals.hp})");
        yield return Shot("cycle_swarm");
        // Aim at a fish and swing, as a knife would, until all five are beaten.
        for (int i = 0; i < 60 && game.swarm.Active; i++)
        {
            var target = game.swarm.Alive.OrderBy(p => Vector3.Distance(p, game.player.EyePosition)).First();
            game.player.LookAt(target);
            yield return Wait(1);
            game.swarm.Strike(game.view.transform.position, game.view.transform.forward, 99, 10);
        }
        Check(!game.swarm.Active && game.swarm.Left == 0, "five hits beat them");
        yield return Stand(PointId.CargoArea);
        yield return Press(Key.G);
        yield return Seconds(1);
        Check(game.Fragments == 1 && Radio(Voss(UIStrings.FragmentFirst)), "Fragment in the cargo, Voss explains the Heart");
        yield return Until(() => ui.Radio.text.text.Contains(UIStrings.RowanFirst), "Rowan answers", 14);
        yield return Seconds(7);
        Check(ui.Current == UIScreenId.Hud && game.Diving && !game.Fragment, "the game goes on after the first Fragment");
        ui.Do(UIAction.HeadBack);
        yield return AnswerHeadBack();
        yield return Wait(5);
        Check(!game.rack.Any(i => i.id == "map_ocean_fragment"), "the Fragment is not put on the gear rack");
        ui.Do(UIAction.SummaryContinue);
        yield return Wait(5);

        for (int n = 2; n <= 4; n++)
        {
            game.ForceFragment();
            cards[n - 1].unlocked = true;
            ui.SetDay(1, 2);
            yield return Sail(n - 1);
            fragment = game.Fragment;
            float far = fragment ? Flat(fragment.transform.position, game.SafeCenter) : 0;
            Check(far > 44, $"Fragment {n} lies far from the ferry: {far:0} m");
            game.player.Place(fragment.transform.position + Vector3.up * 0.3f, 0);
            yield return Wait(3);
            game.inventory.PickUp(fragment);
            yield return Stand(PointId.CargoArea);
            yield return Press(Key.G);
            yield return Seconds(1);
            Check(game.Fragments == n && Radio(Voss(UIStrings.FragmentLines[n - 1])) && ui.Current == UIScreenId.Hud, "Fragment " + n + " stored, the game goes on");
            ui.Do(UIAction.HeadBack);
            yield return AnswerHeadBack();
            yield return Wait(5);
            ui.Do(UIAction.SummaryContinue);
            yield return Wait(5);
        }

        Note("the special mission");
        ui.SetDay(1, 2);
        yield return Stand(PointId.TerminalMap);
        yield return Press(Key.E);
        Check(ui.View<MapView>().missionCard.activeInHierarchy, "the special mission card shows");
        yield return Shot("heart_card");
        ui.Do(UIAction.SpecialMission);
        ui.Do(UIAction.ConfirmYes);
        yield return Wait(5);
        Check(game.Visit == GameDirector.HeartSite && ui.Current == UIScreenId.Hud, "the mission is the destination");
        yield return Stand(PointId.BoardFerry);
        yield return Press(Key.E);
        yield return Until(() => game.Diving && !game.Revealing, "arrived at the Heart", game.data.travelSeconds + GameDirector.RevealSeconds + 5);
        yield return Seconds(1);
        Check(game.Mission && game.Heart && game.inventory.cargo.Count(GameDirector.IsFragment) == 4 && JunkInWorld(4) == 0, "four Fragments in the cargo, the Heart below");
        var hc = game.Heart.GetComponentInChildren<SphereCollider>();
        float away = Flat(hc.bounds.center, game.SafeCenter);
        Check(away >= 60, $"the Heart is far from the ferry: {away:0} m");
        var blocks = Physics.OverlapSphere(hc.bounds.center, 1.8f).Where(c => !c.transform.IsChildOf(game.Heart) && c.bounds.center.y > hc.bounds.min.y && c.bounds.size.y < 20).Select(c => c.name).ToList();
        Check(blocks.Count == 0, "nothing stands in the Heart: " + string.Join(", ", blocks));
        for (int n = 1; n <= 4; n++)
        {
            game.vitals.hp = game.vitals.maxHp;
            game.vitals.oxygen = 1;
            var shard = game.inventory.cargo.First(GameDirector.IsFragment);
            yield return Stand(PointId.CargoArea);
            Check(game.inventory.PickUp(shard), "a Fragment is taken from the cargo");
            if (n == 2)     // a death on the way: it is back in the cargo
            {
                game.vitals.hp = 0;
                yield return Seconds(1);
                Check(game.inventory.cargo.Count(GameDirector.IsFragment) == 3 && game.Planted == 1, "after a death the Fragment is back in the cargo");
                game.inventory.PickUp(game.inventory.cargo.First(GameDirector.IsFragment));
            }
            var heart = game.Heart.GetComponentInChildren<SphereCollider>().bounds.center;
            var to = game.SafeCenter - heart;
            to.y = 0;
            game.player.Place(heart + to.normalized * 4 - Vector3.up * PlayerController.EyeHeight, 0);
            game.player.LookAt(heart);
            yield return Seconds(0.5f);
            game.player.LookAt(heart);
            yield return Wait(2);
            Check(Prompt.StartsWith(UIStrings.PlaceFragment), "prompt at the Heart: " + Prompt);
            if (n == 1 || n == 3) yield return Shot("heart_" + n);
            Hold(Key.E);
            yield return Seconds(GameDirector.PlantSeconds + 0.5f);
            Hold();
            Check(game.Planted == n, "planted " + game.Planted + "/4");
        }
        Check(game.Finale, "the Heart comes alive");
        yield return Seconds(4);
        yield return Shot("heart_alive");
        yield return Until(() => ui.Current == UIScreenId.EndingRestoration, "the Restoration ending", 8);
        yield return Wait(3);
        Check(game.sound.MusicName == "mus_menang" && !game.World, "ending with mus_menang");
        yield return Shot("cycle_ending");
        yield return Button(UIStrings.MainMenu);
        yield return Menu("after the ending");
    }
}
