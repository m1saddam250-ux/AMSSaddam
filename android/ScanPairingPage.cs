using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;
using System.Text.Json;

namespace CreativeAccountant.Mobile;

public sealed class ScanPairingPage : ContentPage
{
    private readonly CameraBarcodeReaderView _camera;
    private readonly Action<string, string> _onPair;
    private bool _completed;

    public ScanPairingPage(Action<string, string> onPair)
    {
        _onPair = onPair;
        Title = "مسح رمز الربط";
        FlowDirection = FlowDirection.RightToLeft;
        _camera = new CameraBarcodeReaderView
        {
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
            Options = new BarcodeReaderOptions
            {
                Formats = BarcodeFormats.QrCode,
                AutoRotate = true,
                Multiple = false
            }
        };
        _camera.BarcodesDetected += OnBarcodesDetected;
        Content = new VerticalStackLayout
        {
            Padding = 16,
            Spacing = 12,
            Children =
            {
                new Label { Text = "وجّه كاميرا الهاتف نحو رمز QR الظاهر في برنامج Windows.", FontSize = 16, HorizontalTextAlignment = TextAlignment.Center },
                _camera,
                new Button { Text = "إلغاء", Command = new Command(async () => await Navigation.PopModalAsync()) }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var permission = await Permissions.RequestAsync<Permissions.Camera>();
        if (permission != PermissionStatus.Granted)
        {
            await DisplayAlert("إذن الكاميرا", "يجب السماح باستخدام الكاميرا لمسح رمز الربط.", "موافق");
            await Navigation.PopModalAsync();
        }
    }

    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        if (_completed) return;
        var raw = e.Results?.FirstOrDefault()?.Value;
        if (string.IsNullOrWhiteSpace(raw)) return;
        _completed = true;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                var url = doc.RootElement.GetProperty("url").GetString() ?? "";
                var key = doc.RootElement.GetProperty("key").GetString() ?? "";
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                    string.IsNullOrWhiteSpace(key))
                    throw new InvalidOperationException("رمز الربط غير صالح.");
                _onPair(url, key);
                await DisplayAlert("تم الربط", "تمت قراءة عنوان الكمبيوتر ومفتاح الربط. اضغط مزامنة الآن للتحقق من الاتصال.", "موافق");
                await Navigation.PopModalAsync();
            }
            catch (Exception ex)
            {
                _completed = false;
                await DisplayAlert("رمز غير صالح", ex.Message, "موافق");
            }
        });
    }
}
