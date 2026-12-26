using System.Drawing;
using System.Windows.Forms;

namespace WaterStandReminder.App.Services;

internal static class TrayIconFactory
{
    public static Icon Create()
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri("/Assets/Pause.ico", UriKind.Relative));
        using var stream = resource.Stream;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
