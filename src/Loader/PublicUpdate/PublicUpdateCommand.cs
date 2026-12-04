using System;
using System.Diagnostics;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using WFAS.HotUpdate;

namespace PBCord.Loader
{
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class PublicUpdateCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            if(WFAS.Update.Revit.VersionedPort.Active)return WFAS.Update.Revit.VersionedPort.Show();
            try
            {
                string year = data.Application.Application.VersionNumber;
                var channel = PublicReleaseCatalog.LocalChannel(PublicProduct.PBCord,year);
                Version current = Core.CurrentVersion;
                var release = PublicReleaseCatalog.Check(PublicProduct.PBCord,year,channel);
                if (release == null) { TaskDialog.Show("PBCord","Нет опубликованного выпуска. Канал: " + channel); return Result.Succeeded; }
                if (!ReleaseChannelPolicy.IsNewer(release.Version,current))
                {
                    TaskDialog.Show("PBCord","Установлена актуальная или более новая версия. Канал: "+channel);
                    return Result.Succeeded;
                }
                var dialog = new TaskDialog("PBCord") { MainInstruction="Доступна версия " + release.Tag,
                    MainContent="Канал: " + channel + "\nRevit: " + year +
                    "\nАвтоматическая установка пока отключена до проверки подлинности и приёмки.",
                    CommonButtons=TaskDialogCommonButtons.Close };
                dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1,"Открыть официальный выпуск");
                if (dialog.Show() == TaskDialogResult.CommandLink1)
                    Process.Start(new ProcessStartInfo(release.ReleaseUrl) { UseShellExecute=true });
                return Result.Succeeded;
            }
            catch (Exception ex) { TaskDialog.Show("PBCord","Не удалось проверить обновление: " + ex.GetType().Name); return Result.Cancelled; }
        }
    }
}
