using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // PREVIEW ONLY: sample data and fake outcomes so the screens can be clicked through.
    // Delete this component (and the Preview object) when real game code drives the UIManager.
    public class UIDemo : MonoBehaviour
    {
        public UIManager ui;
        public GameObject previewList;
        public float loadingSeconds = 2.5f;
        public SellView.Item[] cargo;       // sample ferry cargo
        public SellView.Item[] lost;
        public Sprite bottle, knife, flare, tank, harpoon, scooter, baton;

        List<SellView.Item> hold;

        void Awake() => ui.ActionRequested += OnAction;

        void Start() { ResetData(); ui.SetHasSave(true); }     // the preview menu shows Continue

        public void ResetData()
        {
            hold = cargo.ToList();
            ui.SetDay(2, 1);
            ui.SetMoney(120);
            ui.SetQuota(180, 450);
            ui.SetTime(750);
            ui.SetTotalTrash(37);
            var shop = ui.View<ShopView>();
            shop.shopLevel = 1;
            foreach (var e in shop.entries) e.owned = false;
            foreach (var e in ui.View<UpgradeView>().entries) e.owned = false;
            var maps = ui.View<MapView>().cards;
            for (int i = 0; i < maps.Length; i++) maps[i].unlocked = i == 0;
            ui.SetFragments(1);
            ui.View<SellView>().SetCargo(hold);
            ui.View<SummaryView>().Set(hold, lost);
            ui.Refresh();
            SetHud(0);
        }

        void OnAction(UIAction action, int arg)
        {
            var sell = ui.View<SellView>();
            var shop = ui.View<ShopView>();
            switch (action)
            {
                case UIAction.NewGame:
                case UIAction.TryAgain:
                case UIAction.MainMenu:
                    ResetData();
                    break;
                case UIAction.SellOne:
                    if (arg < hold.Count) Sell(sell, new List<SellView.Item> { hold[arg] });
                    break;
                case UIAction.SellAll:
                    Sell(sell, hold.ToList());
                    break;
                case UIAction.Buy:
                    var item = shop.entries[arg];
                    item.owned = item.once;
                    ui.SetMoney(ui.money - item.price);
                    break;
                case UIAction.BuyUpgrade:
                    var upgrade = ui.View<UpgradeView>().entries[arg];
                    upgrade.owned = true;
                    if (arg < 2) shop.shopLevel = arg + 2;
                    ui.SetMoney(ui.money - upgrade.price);
                    break;
                case UIAction.UnlockMap:
                    var map = ui.View<MapView>().cards[arg];
                    map.unlocked = true;
                    ui.SetMoney(ui.money - map.unlockCost);
                    break;
                case UIAction.SelectMap:
                case UIAction.SpecialMission:
                    SetHud(0);
                    StartCoroutine(FinishLoading());
                    break;
                case UIAction.HeadBack:
                    ui.View<SummaryView>().Set(hold, lost);
                    ui.Show(UIScreenId.DaySummary);
                    break;
                case UIAction.SummaryContinue:
                    if (ui.day >= 3) ui.SetDay(3, ui.cycle, true); else ui.SetDay(ui.day + 1, ui.cycle);
                    break;
                case UIAction.SubmitQuota:
                    if (ui.sold < ui.quota) ui.Show(UIScreenId.GameOver);
                    else { ui.SetDay(1, ui.cycle + 1); ui.SetQuota(0, 600); ui.Show(UIScreenId.Base); }
                    break;
                case UIAction.PreviewToggle:
                    previewList.SetActive(!previewList.activeSelf);
                    break;
                case UIAction.PreviewHud:
                    ui.Show(UIScreenId.Hud);
                    SetHud(arg);
                    break;
                case UIAction.PreviewRadio:
                    ui.Show(UIScreenId.Base);
                    ui.ShowRadio(UIStrings.Voss, UIStrings.RadioWelcome, 999);
                    previewList.SetActive(false);
                    break;
                case UIAction.ShowScreen:
                case UIAction.OpenScreen:
                    previewList.SetActive(false);
                    break;
            }
        }

        void Sell(SellView view, List<SellView.Item> sold)
        {
            if (sold.Count == 0) return;
            foreach (var s in sold) hold.Remove(s);
            int total = sold.Sum(s => s.price);
            ui.SetMoney(ui.money + total);
            ui.SetQuota(ui.sold + total, ui.quota);
            view.SetCargo(hold);
            view.ShowFact(sold[Random.Range(0, sold.Count)]);
        }

        IEnumerator FinishLoading()
        {
            yield return new WaitForSecondsRealtime(loadingSeconds);
            if (ui.Current == UIScreenId.Loading) ui.Show(UIScreenId.Hud);
        }

        // 0 diving, 1 danger, 2 tangled, 3 refill and tutorial, 4 oil, 5 radar and radio.
        public void SetHud(int state)
        {
            var hud = ui.Hud;
            hud.ClearEffects();
            ui.Radio.Hide();
            HudView.Slot Item(Sprite icon, int count = 0) => new HudView.Slot { icon = icon, count = count };
            HudView.Slot Metered(Sprite icon, float charge) => new HudView.Slot { icon = icon, charge = charge, metered = true };
            bool danger = state == 1;
            var slots = danger
                ? new[] { Metered(tank, 0.6f), Item(flare, 3), Item(baton), Item(knife), Metered(scooter, 0.35f), Item(harpoon), Item(bottle) }
                : new[] { Metered(tank, 1), Item(knife), Item(flare, 2) };
            ui.SetSlots(slots, danger ? 2 : 1);
            ui.SetOxygen(new[] { 0.8f, 0.12f, 0.25f, 0.55f, 0.65f, 0.7f }[state]);
            ui.SetHp(new[] { 100, 25, 55, 100, 80, 90 }[state], 100);
            hud.SetItemStatus(danger ? "Stun Baton  3/8" : "");
            hud.SetGrapple(danger, 0.65f);
            hud.SetTangled(state == 2);
            if (danger) { hud.SetGuarded("Old TV"); ui.ShowMessage(UIStrings.TwoMinutes, 999); }
            else if (state == 2) hud.SetPrompt("");
            else if (state == 3) { ui.ShowRefillPrompt(); ui.ShowMessage(UIStrings.Tutorial[1], 999); }
            else if (state == 4) { hud.SetPrompt(UIStrings.Drop); hud.ShowOil(999); }
            else if (state == 5)
            {
                hud.SetRadarOpen(true);
                ui.SetRadar(30, new Vector2(-20, -35), new Vector2(28, 22), new Vector2(-32, 12));
                ui.ShowRadarWarning();
                ui.ShowRadio(UIStrings.Voss, UIStrings.RadioSignal, 999);
            }
            else hud.SetPrompt(UIStrings.PickUp.Replace("{item}", "Plastic Bottle"));
        }
    }
}
