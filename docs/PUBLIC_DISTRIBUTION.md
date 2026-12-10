# PBCord — единая схема распространения WFAS Update 3.0

PBCord остаётся самостоятельным продуктом со своими исходниками, AssemblyName, AddInId, Bootstrap, Loader, настройками и версией.

- Одна каноническая ветка main; Alpha/Stable branches и каналы отменены.
- Один поток публикации из принятого main. Версии PBCord, WFAS_Tools и WFAS_Calculations независимы.
- ToolsRegistry использует статусы Stable, Experimental, Service и Retired. Stable — статус функции, не канал.
- Update 3.0 — единый channel-free contract; источники: официальный GitHub Releases и согласованная сетевая папка.
- Переход с Update 2.x — чистая установка при закрытом Revit; старое хранилище не мигрируется и существующая установка не перезаписывается.
- Первоначальная установка PBCord имеет CMD first-install candidate: команды вводятся по одной строке, staging выполняется в пользовательском Addins, манифест .addin активируется последним. Нет BAT/EXE/PowerShell/Git/SDK на ПК сотрудника.
- Проверяются product/version/Revit year, package allowlist, SHA256, Bootstrap/Loader identity и rollback.
- CI Update3 first-install 4/4 прошёл для Revit 2024–2027, но live Revit и корпоративная приёмка ещё не выполнены.
- Никакая публикация/массовая установка не разрешена до практической приёмки и решения владельца.
