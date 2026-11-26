namespace TaskbarMonster.Platform
{
    /// <summary>Lệnh từ menu icon khay hệ thống. Các lệnh Debug chỉ có trong bản build test (TM_DEBUG).</summary>
    public enum TrayCommand
    {
        ToggleVisible,
        Quit,
        OpenEggShop,
        OpenQuests,
        OpenCatalog,
        OpenSettings,
        OpenGuide,
        OpenToyTray,
        ToggleFocus,
        DebugAddRareFood,
        DebugRerollQuests,
        DebugResetToEgg,
        DebugSkipHour,
        DebugMakeHungry,
        DebugSpeed1,
        DebugSpeed60,
        DebugSpeed600
    }
}
