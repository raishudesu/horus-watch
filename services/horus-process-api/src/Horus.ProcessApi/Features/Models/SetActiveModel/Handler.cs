using Horus.ProcessApi.Inference;
using Horus.ProcessApi.Persistence;
using MediatR;

namespace Horus.ProcessApi.Features.Models.SetActiveModel;

/// <summary>Next analyses use the new model; one already running finishes on the old one.</summary>
public sealed class Handler(IModelRuntime runtime, HorusDbContext db) : IRequestHandler<Command, Response?>
{
    public async Task<Response?> Handle(Command command, CancellationToken cancellationToken)
    {
        var tag = ModelCatalog.Normalize(command.Tag);
        if ((await runtime.ListAsync(cancellationToken)).All(m => m.Tag != tag))
            return null;

        var setting = await db.AppSettings.FindAsync([StoredActiveModel.SettingKey], cancellationToken);
        if (setting is null)
            db.AppSettings.Add(new AppSetting { Key = StoredActiveModel.SettingKey, Value = tag });
        else
            setting.Value = tag;
        await db.SaveChangesAsync(cancellationToken);
        return new Response(tag);
    }
}
