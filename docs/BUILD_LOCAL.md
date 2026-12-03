# PBCord 0.7.1 — сборка и проверка

В публичном репозитории доступны стандартные GitHub-hosted runners. Actions → Build PBCord → Run workflow → all для четырёх версий Revit. Для отдельной локальной проверки на Windows используйте tools/build-local.cmd или tools/validate-revit.ps1 с соответствующим годом. Не подключайте приватные self-hosted runners. Пакеты не устанавливаются автоматически. MetadataWorker для 2024 принимается отдельно; без него пакет имеет статус legacy-review-only. Полная практическая приёмка внутри Revit обязательна перед Stable.
