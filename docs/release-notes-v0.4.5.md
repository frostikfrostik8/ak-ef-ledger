# AK:EF Ledger v0.4.5 — UI, Russian content and snapshot resilience

## English

UI and localization release. No database schema changes.

- The roster card now shows six rarity stars on the left and the operator
  level on the right instead of the old chevrons.
- Long translated labels are shortened only when they do not fit the available
  width (`Эндминистратор` → `Энд-тор`). Long words are abbreviated in the
  middle (`Вылазка в Грав-ство`); the full string stays in the tooltip.
- The dynamics A/B selector highlights the chosen range on the chart and shows
  the delta for that range; both selectors are explicitly two-way.
- The operator detail image is square, trimmed to its visible alpha bounds,
  scaled to fit and centered; it is never cropped or shifted into a corner.
  Roster portraits use the same adaptive view. The stats column is compact.
- The operator detail window uses the dark application palette and a compact
  grid. Weapon names, skill types and rarity are localized; the bright paper
  layer is gone.
- The Skport key screen uses the same `CardBorder`, `GhostButton` and
  `PrimaryButton` styles as the rest of the application.
- Achievements are clickable cards with a short description. A detail window
  shows the full title, description, condition, group, level and date.
- Russian content catalogue: 164 achievements, 30 weapons and 74 missions in
  `content.ru.json`. Names are matched by the exact API name, not by a slug or
  a similar title, so an achievement cannot be confused with a mission.
- Six v1.7 achievements had no confirmed Russian source. Their names are
  translated meaningfully, carry `title_status: translation_unverified` and
  are listed in `_meta.unverified_titles`; they are not replaced with a
  similar achievement.
- Legacy diff summaries (`+N оп.`, `пот ×N`, `домены`, `поселения`) are read
  by `DiffSummaryCodec` and rendered again without losing numbers. Counter
  labels are resolved by stable keys, not by the Russian label stored in the
  database.
- `snapshot.py` uses a 120-second HTTP timeout for slow VPN/maintenance
  responses (two attempts on a timeout) and prints a stable
  `SNAPSHOT_ERROR:<code>:<text>` line. The app shows a “Snapshot failed”
  banner with **Retry**, a short reason and a technical detail line; a
  10-minute process guard prevents an infinite wait.
- The snapshots table fits 1024 px: compact date, changes column and icon
  actions; `WORLD`/`BP`, `trstar`, the application version from the assembly
  and `Ratio` with a missing max are handled.
- Art progress is contextual: under **Download** for the pack, under
  **Download art automatically** for the API queue (`N of M`).
- Keyboard focus uses a visible accent frame.

## Русский

Релиз интерфейса и локализации. Схема БД не меняется.

- Карточка ростера: шесть звёзд редкости слева, уровень оперативника
  справа вместо старых стрелок.
- Длинные переводы сокращаются только при реальном переполнении
  (`Эндминистратор` → `Энд-тор`). У длинных слов сокращается середина
  (`Вылазка в Грав-ство`); полная строка остаётся в ToolTip.
- Сравнение A/B в «Динамике» подсвечивает выбранный диапазон на графике и
  показывает дельту за этот диапазон; оба селектора явно TwoWay.
- Арт в окне оперативника стал квадратным и крупнее; колонка показателей
  компактная, без растягивания на пустое место.
- Окно оперативника переведено на тёмные тона приложения и компактную
  сетку. Названия оружия, типы навыков и редкость — по-русски; яркий
  бумажный слой убран.
- Экран ключа Skport использует те же `CardBorder`, `GhostButton` и
  `PrimaryButton`, что и всё приложение.
- Достижения стали кликабельными карточками с кратким описанием. Отдельное
  окно показывает название, описание, условие, группу, уровень и дату.
- RU-каталог контента: 164 достижения, 30 оружий и 74 миссии в
  `content.ru.json`. Сопоставление — по точному имени API, а не по slug или
  похожему названию, поэтому достижение не путается с миссией.
- Для шести достижений v1.7 не нашлось подтверждённого русского источника.
  Их названия переведены смыслово, имеют `title_status: translation_unverified`
  и перечислены в `_meta.unverified_titles`; похожими достижениями они не
  подменяются.
- Старые сводки (`+N оп.`, `пот ×N`, `домены`, `поселения`) читаются
  `DiffSummaryCodec` и собираются заново без потери чисел. Подписи счётчиков
  берутся по стабильным ключам, а не по русской подписи из БД.
- `snapshot.py` ждёт ответ до 120 с (VPN/техработы), на таймаут — две
  попытки, и печатает стабильную строку `SNAPSHOT_ERROR:<code>:<text>`.
  Приложение показывает плашку «Снимок не удался» с кнопкой **Повторить**,
  короткой причиной и технической строкой; предохранитель процесса — 10 мин.
- Таблица снимков помещается в 1024 px: короткая дата, колонка «Изменения»,
  действия иконками; `МИР`/`ПРОТО`, `trstar`, версия из assembly и `Ratio`
  без max обработаны.
- Прогресс арта контекстный: под «Скачать» — для пака, под «Скачивать арт
  автоматически» — для очереди API («скачано N из M»).
- Клавиатурный фокус показывает заметную акцентную рамку.
