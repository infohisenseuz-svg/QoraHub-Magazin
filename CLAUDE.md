# CLAUDE.md — правила работы над QoraHub Магазин

QoraHub Магазин — касса и учёт для магазинов (первый пилот: магазин автокрасок). Отдельный продукт от клубного QoraHub
(github.com/infohisenseuz-svg/GameHub, ветка qora). Клубный QoraHub не трогать: код оттуда только копируем сюда.

## Источник правды
- `docs/STAGES.md` — этапы и что входит в каждый.
- Бизнес-правила, которые унаследованы от клубного QoraHub: журнал денег (LedgerEntries) и аудит (AuditLog) только
  дописываются — UPDATE/DELETE запрещены триггером в базе; ошибки исправляются сторно. Каждая денежная операция идёт
  с operationId (идемпотентность). Деньги — целые суммы (long, сум).
- В коде «Club» = один магазин (точка). Имя осталось от клубного кода; на экранах — «магазин».

## Владелец проекта
- Владелец — не программист. Windows, только GitHub Desktop (git в командной строке нет).
- Ответы — по-русски, коротко, нумерованными шагами «сделай это».
- Всё, что можно проверить в облаке (сборка, миграции, запуск с PostgreSQL, браузер), проверяет Claude сам.

## Приоритеты
Корректность → целостность данных → безопасность → надёжность → восстановимость → UX → производительность.

## Дисциплина
- Один этап за раз. Не усложнять: «нам это нужно сейчас?».
- Ничего не хардкодить: Id, цены, URL, секреты, даты.
- Секреты: dev — `dotnet user-secrets`, на ПК магазина — переменные окружения машины. В Git — никогда.
- Тексты интерфейса: `tools/i18n/texts_m*_*.py` (RU и UZ), потом `python3 tools/i18n/gen_resx.py`.
- Схема БД меняется только миграцией EF (`dotnet ef migrations add <Имя> -o Migrations` в `src/QoraHub.Magazin`).

## Честность результатов
- Не писать PASS / DONE, если сборка или тест не запускались. Непроверенное — `NOT VERIFIED` и почему.

## Сборка и пакет
- GitHub Actions (`.github/workflows/build.yml`): в PR — сборка и тесты; после слияния в main — установщик в Releases с тегом
  `v<Version>`. Чтобы вышла новая версия, в PR поднимать `<Version>` в `Directory.Build.props`. Магазин обновляется кнопкой
  Настройки → Обновление (скачивает релиз, проверяет SHA-256, запускает install-magazin.ps1 -Quiet задачей Windows).
- `tools/build/build_all.sh` (облако) и `tools/build/BUILD_ALL.ps1` (Windows): тексты → restore → build.
- `tools/build/publish.sh` / `publish.ps1`: папка установщика `dist/QoraHubMagazin` (INSTALL.cmd) и zip.
- Локальный запуск: `ConnectionStrings__Magazin="Host=localhost;Database=qorahub_magazin;Username=postgres;Password=..." dotnet run` в `src/QoraHub.Magazin`, адрес http://localhost:5090.
