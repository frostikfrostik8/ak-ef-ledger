# AK:EF Ledger v0.4.6 - hardening and UI cleanup (unreleased)

## English

Prepared maintenance release; not published yet. No database schema changes.

- A global dispatcher exception handler now writes a sanitized crash log to
  `%LOCALAPPDATA%\AkEfLedger\logs`. Account ids, Bearer/JSON token fields and
  the current user name are redacted; the app keeps running and shows the log
  path in the status bar. A startup exception before the main window is loaded
  shows a message and shuts down instead of leaving an invisible process.
- `AsyncRelayCommand` catches and logs exceptions from `async void` instead of
  sending them to the dispatcher.
- Art operations are honest about failures: removing a locked art pack reports
  an error, and a manually selected folder inside the downloaded pack is not
  deleted. Settings reads/writes are serialized; an unreadable `settings.json`
  is preserved, an empty/corrupt one is backed up to `.bad`, and the auto-art
  toggle reverts if saving fails.
- Defensive parsing: `LoadRooms` only accepts a JSON array, invalid
  `chars_json` is caught, and temporary art archives are deleted safely.
- Horizontal scrollbars scroll in the normal direction; vertical scrollbars
  keep their old behavior.
- Art downloads are size-limited: 4 MB for an icon, 24 MB for full art, 64 MB
  for the art-pack zip, 256 MB unpacked and 32 MB for `snapshot.py`'s art
  cache. Both `Content-Length` and the bytes actually read are checked.
- The operator-art queue no longer scans files on the UI thread. `CollectPending`
  runs in the background, accepts cancellation, and reads thread-safe operator
  dictionaries; stale progress callbacks are ignored. Rapid snapshot switching
  stays responsive.
- `make_art_pack.py` requires `--force` to replace a non-empty output folder and
  refuses to use the source folder as output. `sync.py` creates `context/`
  before writing its legacy report.
- The duplicated "Core" block is removed from Overview.
- Achievements open in batches: the first 16 cards are built immediately and
  the rest follow at background priority. A local one-run measurement at
  1480×920 gave about 147 ms for the first layout instead of about 1209 ms;
  the page is no longer built twice on startup or from button navigation.
- README RU/EN were trimmed: no obvious Skport-key feature bullet, no version
  history, no "not committed" line, no duplicated FAQ entries and no version
  labels in screenshot captions.

## Русский

Подготовленный обслуживающий релиз; ещё не опубликован. Схема базы данных не
меняется.

- Глобальный обработчик исключений пишет очищенный лог в
  `%LOCALAPPDATA%\AkEfLedger\logs`. UID аккаунта, строки, похожие на токены, и
  имя пользователя вырезаются; приложение продолжает работу и показывает путь
  к логу в статус-баре.
- `AsyncRelayCommand` ловит и логирует исключения из `async void`, а не
  отправляет их в диспетчер.
- Операции с артом больше не врут об успехе: занятый арт-пакет теперь даёт
  ошибку удаления, а неудачная запись `settings.json` показывается
  локализованным сообщением. Чтение и запись настроек сериализованы.
- Защитный разбор данных: `LoadRooms` принимает только JSON-массив, битый
  `chars_json` перехватывается, временные архивы арта удаляются безопасно.
- Горизонтальные полосы прокрутки двигаются в обычную сторону; вертикальные
  работают как раньше.
- Загрузка арта ограничена по размеру: 4 МБ на иконку, 24 МБ на полный арт,
  64 МБ на zip арт-пака и 32 МБ на кэш арта в `snapshot.py`. Проверяются и
  `Content-Length`, и фактически прочитанные байты.
- Очередь арта больше не сканирует файлы на UI-потоке: `CollectPending`
  работает в фоне, а словари оперативников потокобезопасны. Быстрое
  переключение снимков остаётся отзывчивым.
- `make_art_pack.py` требует `--force` для пересборки непустой папки и
  запрещает `--out == --source`. `sync.py` создаёт `context/` перед записью
  отчёта.
- Дублирующий блок «Ядро» убран из «Обзора».
- «Достижения» открываются пачками: первые 16 карточек строятся сразу,
  остальные добавляются в фоне. Локальный замер в один прогон при 1480×920:
  первый layout — около 147 мс вместо ~1209 мс; страница больше не создаётся
  дважды при старте.
- README RU/EN сокращены: убраны очевидный пункт про экран ключа Skport,
  история версий, строка «не коммитятся», дубли в FAQ и номера версий в
  подписях скриншотов.
