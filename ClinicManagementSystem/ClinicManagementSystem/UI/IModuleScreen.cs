namespace ClinicManagementSystem.UI
{
    /// <summary>
    /// A module screen that FrmMain builds once and keeps while the user is logged in.
    /// RefreshData() reloads it exactly like the screen's own Refresh button, so a revisit
    /// never shows stale data.
    /// </summary>
    internal interface IModuleScreen
    {
        void RefreshData();
    }
}
