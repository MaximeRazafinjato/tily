using Tily.Core.Session;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    public const string UnknownCategoryMessage = "Catégorie de synchronisation inconnue : rien n'a été enregistré.";
    public const string DependentCategoryMessage = "Les adresses, les notes et le texte des panes dépendent de la session : cochez aussi Session.";

    private static readonly SyncPathContextModel NeutralPaths = new(@"C:\", [], [], [], _ => false, _ => false);

    public SyncSettingsModel Change(Func<SyncSettingsModel, SyncSettingsModel> change) => Update(change);

    public string UseDeviceName(string name) =>
        SyncDeviceNames.IsValid(name)
            ? Update(current => string.Equals(current.DeviceName, name, StringComparison.Ordinal) ? current : current with { DeviceName = name }).DeviceName
            : throw new SyncException(SyncEngineMessages.InvalidDeviceName);

    public SyncSettingsModel SetCategories(IReadOnlyDictionary<string, bool> categories) =>
        Update(current =>
        {
            var next = current.Categories;
            foreach (var (id, isChecked) in categories)
            {
                next = SyncCategories.TryParse(id, out var category) ? next.With(category, isChecked) : throw new SyncException(UnknownCategoryMessage);
            }

            if (!next.Session && SyncCategories.All.Any(category => SyncCategories.DependsOnSession(category) && next.IsChecked(category)))
            {
                throw new SyncException(DependentCategoryMessage);
            }

            return next == current.Categories ? current : current with { Categories = next };
        });

    public IReadOnlyList<SyncDeviceNoticeModel> ObserveRegistry(SyncRegistryUpdateModel registry)
    {
        AdoptGenesis(registry);
        var notices = registry.Added.Where(device => !device.Current).Select(NoticeOf).Where(notice => notice.IsValid()).ToList();
        if (notices.Count > 0)
        {
            Update(current => current with
            {
                DeviceNotices = [.. current.DeviceNotices.Where(notice => !notices.Any(added => string.Equals(added.Id, notice.Id, StringComparison.OrdinalIgnoreCase))), .. notices]
            });
        }

        return notices;
    }

    public string? AutomaticFingerprint(SessionModel session)
    {
        if (StructureFingerprint(session) is not { } structure)
        {
            return null;
        }

        if (!Settings().Categories.Includes(SyncCategory.Notes))
        {
            return structure;
        }

        try
        {
            var export = SyncSessionCodec.Export(session, new SyncExportContextModel(NeutralPaths, false, new Dictionary<string, string>(), 0));
            return $"{structure}|{SyncSessionCodec.NotesFingerprint(export.Notes)}";
        }
        catch (SyncException)
        {
            return structure;
        }
    }

    private static SyncDeviceNoticeModel NoticeOf(SyncDeviceInfoModel device) =>
        new(device.Id, SyncSettingsModel.CleanDeviceName(device.Name), device.Fingerprint, MethodOf(device.Method), device.AddedAt);

    private static SyncDeviceNoticeMethod MethodOf(SyncJoinMethod? method) => method switch
    {
        SyncJoinMethod.Passphrase => SyncDeviceNoticeMethod.Passphrase,
        SyncJoinMethod.Recovery => SyncDeviceNoticeMethod.Recovery,
        _ => SyncDeviceNoticeMethod.Code
    };
}
