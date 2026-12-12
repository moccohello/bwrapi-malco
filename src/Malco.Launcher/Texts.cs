using System.Text.Json;

namespace Malco.Launcher;

internal sealed class Texts(bool korean)
{
    public bool Korean { get; } = korean;
    public string LanguageCode => Korean ? "ko-KR" : "en-US";

    public static Texts Resolve(InstallRoot root)
    {
        try
        {
            var layout = Path.Combine(root.Data, "hud-layout.json");
            if (File.Exists(layout))
            {
                using var document = JsonDocument.Parse(File.ReadAllBytes(layout));
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in document.RootElement.EnumerateObject())
                    {
                        if (!property.Name.Equals("language", StringComparison.OrdinalIgnoreCase) ||
                            property.Value.ValueKind != JsonValueKind.String) continue;
                        var value = property.Value.GetString() ?? "";
                        if (value.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) return new Texts(true);
                        if (value.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return new Texts(false);
                    }
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
        }
        return new Texts((Native.GetUserDefaultUILanguage() & 0x3FF) == 0x12);
    }

    private string T(string ko, string en) => Korean ? ko : en;

    public string WindowTitle => T("Malco 업데이트", "Malco Update");
    public string Update => T("업데이트", "Update");
    public string Later => T("나중에", "Later");
    public string Retry => T("다시 시도", "Retry");
    public string OpenDownloads => T("다운로드 페이지 열기", "Open download page");
    public string Close => T("닫기", "Close");
    public string Cancel => T("취소", "Cancel");

    public string OfferHeading(string version, bool required) => required
        ? T("Malco " + version + " 필수 업데이트", "Malco " + version + " required update")
        : T("Malco " + version + " 업데이트", "Malco " + version + " update");

    public string OfferMessage(bool required) => required
        ? T("이 업데이트를 설치해야 Malco를 계속 사용할 수 있습니다.", "This update must be installed to keep using Malco.")
        : T("지금 업데이트하거나 나중에 할 수 있습니다.", "Update now, or keep the current version for now.");

    public string Downloading(long received, long total) =>
        T("업데이트를 받는 중", "Downloading the update") + "  " +
        (total > 0 ? received * 100 / total : 0) + "%  (" + Megabytes(received) + " / " + Megabytes(total) + " MB)";

    public string Installing => T("설치하는 중...", "Installing...");
    public string FailedHeading => T("업데이트하지 못했습니다", "The update could not be installed");

    public string Failure(FailureKind kind) => kind switch
    {
        FailureKind.Network => T(
            "네트워크 문제로 업데이트를 받지 못했습니다. 인터넷 연결을 확인하고 다시 시도해 주세요.",
            "The update could not be downloaded. Check the internet connection and try again."),
        FailureKind.Storage => T(
            "업데이트 파일을 저장하지 못했습니다. 저장 공간과 폴더 권한을 확인해 주세요.",
            "The update files could not be saved. Check free disk space and folder permissions."),
        _ => T(
            "받은 업데이트가 올바르지 않습니다. 잠시 뒤 다시 시도하거나 다운로드 페이지에서 새로 설치해 주세요.",
            "The downloaded update is not valid. Try again later, or reinstall from the download page.")
    };

    public string BlockedHeading => T("필수 업데이트가 필요합니다", "A required update is needed");

    public string BlockedMessage => T(
        "필수 업데이트를 받을 수 없어 Malco를 시작하지 않았습니다. 인터넷 연결을 확인하고 다시 시도하거나 다운로드 페이지에서 새로 설치해 주세요.",
        "Malco was not started because the required update is not available. Check the internet connection and try again, or reinstall from the download page.");

    public string StartFailedHeading => T("새 버전을 시작하지 못했습니다", "The new version did not start");

    public string StartFailedMessage => T(
        "필수 업데이트가 정상적으로 시작되지 않아 이전 버전으로 되돌렸습니다. 이전 버전은 사용할 수 없으니 다운로드 페이지에서 Malco를 새로 설치해 주세요.",
        "The required update did not start, so Malco returned to the previous version, which can no longer be used. Reinstall Malco from the download page.");

    public string NoReleaseHeading => T("실행할 Malco가 없습니다", "No Malco version to start");

    public string NoReleaseMessage => T(
        "설치된 Malco를 찾지 못했거나 시작하지 못했습니다. 다운로드 페이지에서 Malco를 새로 설치해 주세요.",
        "No installed Malco version could be started. Reinstall Malco from the download page.");

    public string StillRunningHeading => T("Malco가 아직 실행 중입니다", "Malco is still running");

    public string StillRunningMessage => T(
        "업데이트를 설치하려면 Malco를 종료해야 합니다. Malco를 종료한 뒤 다시 시도해 주세요.",
        "Malco must be closed to install the update. Close Malco and try again.");

    public string BusyHeading => T("다른 Malco 업데이트 창이 열려 있습니다", "Another Malco update window is open");

    public string BusyMessage => T(
        "열려 있는 Malco 업데이트 창을 마친 뒤 다시 시도해 주세요.",
        "Finish the open Malco update window, then try again.");

    private static string Megabytes(long bytes) => (Math.Max(bytes, 0) / 1048576.0).ToString("0.0");
}
