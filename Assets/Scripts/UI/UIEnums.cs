namespace DeepSeaDive.UI
{
    // Prefabs store the numbers: after changing these lists, run Deep Sea Dive > Build UI.
    public enum UIScreenId
    {
        MainMenu, Settings, Intro, Base, Pause, Confirm, Loading, Hud, DaySummary, Sell, Shop, Upgrades,
        Map, FerryBoard, GameOver, EndingRestoration, EndingEarly, SignalLost, Storage, Developer
    }

    public enum UIAction
    {
        None, NewGame, Continue, OpenScreen, ShowScreen, Back, QuitGame, IntroNext, QuitToMenu, ConfirmYes,
        SellOne, SellAll, Buy, ShopTab, BuyUpgrade, SelectMap, UnlockMap, SubmitQuota, SpecialMission,
        HeadBack, SummaryContinue, TryAgain, MainMenu, PreviewToggle, PreviewHud, ToggleCamera,
        Tutorial, ToggleRadar, PreviewRadio, SkipTutorial, DeveloperStart, DeveloperTool
    }

    public enum CardState { Buy, NotEnough, Locked, Owned }

    public enum UIValue { Money, Day, Cycle, Quota, QuotaBar, Time, TotalTrash, CreditsAmount }
}
