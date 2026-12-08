using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace ClinicManagementSystem.UI
{
    /// <summary>
    /// Thread-safe UI updates. A WinForms control may only be touched by the thread that created it
    /// (the UI thread); code running on a background task (e.g. the network receive loop) must hand
    /// the work over. Cross-thread checks stay ON: this helper is how we respect them.
    /// </summary>
    public static class UiThread
    {
        /// <summary>
        /// Runs <paramref name="action"/> on <paramref name="control"/>'s UI thread:
        /// directly when already on it, otherwise queued with BeginInvoke (asynchronous, so the calling
        /// background thread never waits for the UI). Does nothing once the control is gone.
        /// </summary>
        public static void RunOnUi(Control control, Action action)
        {
            if (control == null || control.IsDisposed || control.Disposing || !control.IsHandleCreated) return;

            if (control.InvokeRequired)
            {
                try
                {
                    control.BeginInvoke(new Action(() =>
                    {
                        if (!control.IsDisposed) action();   // the form may have closed while the call waited
                    }));
                }
                catch (InvalidOperationException ex)
                {
                    // The window handle was destroyed between the check and the call (form closing).
                    Debug.WriteLine("[UiThread] UI update skipped: " + ex.Message);
                }
            }
            else
            {
                action();
            }
        }
    }
}
