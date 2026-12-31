PowerMenu Universal v7.1
Windows 11 x64  |  Русский · English
© 2026 mansorry-dev  |  GNU GPL v3 only  |  LICENSE + NOTICE.md
Разработано с помощью OpenAI Codex. Программа поставляется без гарантий
в пределах, допускаемых законом. Исходники / Corresponding source
https://github.com/mansorry-dev/PowerMenu-Universal/releases
PowerMenu-Universal-v7.1-source.zip

БЫСТРЫЙ СТАРТ

Закройте предыдущую версию через значок в трее → «Выход». Для проверки
сохраните копию %LOCALAPPDATA%\PowerMenuRU перед первым запуском v7.1.
Версии используют одну папку настроек. При запущенной v7 второй экземпляр
просто откроет её меню.

ZIP — распакуйте всю папку PowerMenu в постоянное место и запустите
PowerMenu.exe. Установка основной программы и права администратора не нужны.
MSI — выберите Install для установки только для текущего пользователя.
Потом откройте PowerMenu Universal через «Пуск». Используйте один вариант.
Программа и установщик пока не подписаны. Проверяйте источник и SHA-256.

Первое открытие — Ctrl + Alt + F10. Если уже есть настройки, сохранится
старая клавиша. Выберите режим мышью или стрелками и Enter. Esc закрывает
меню. Значок в трее открывает меню и настройки. Полный выход — через трей.
В «Настройках» → «Запуск и клавиши» меняются автозапуск, клавиша меню и
сочетания для режимов и затемнения. После перемещения программы проверьте
автозапуск. Язык переключается сразу в разделе «Язык, тема, версия».
Чтобы перезапустить PowerMenu, закройте его диалоговые окна и выберите
«Перезапустить» в контекстном меню значка в области уведомлений.
Программа запустится в фоне. Таймер выключения отменяется с подтверждением.

РЕЖИМЫ

Турбо — высокая производительность, 30 минут до отключения экрана, без сна.
Обычный — баланс, 10 минут до отключения экрана, сон через 45 минут.
Эко — экономия, 1 минута до отключения экрана, без сна.
Это начальные интервалы. Ноль в таймерах означает «никогда». При поддержке
схемы таймер гибернации отключён. Таймеры действуют и на батарее. Системные
ограничения и критический заряд могут изменить поведение. Режимы без сна
ускоряют разряд ноутбука. После выхода из приложения схема остаётся активной.

«Профиль» открывает пользовательские схемы. «Создать» копирует выделенный
профиль. «Параметры» задают таймеры, пределы ЦП, ускорение, энергосбережение
и NVIDIA при наличии поддержки. «Включить» активирует профиль. Для удаления
сначала смените режим. Неиспользуемые схемы остаются в Windows.

Авто-Эко на новом ПК выключено. Начальный интервал 30 минут. Учитываются
клавиатура, мышь, XInput, воспроизведение через медиасеансы Windows, процессы
игр и признаки загрузки. Укажите игры и папки в «Доп. настройки» → «Активность».
По умолчанию в списке игр Fortnite. Для BITS и записей в папках загрузок есть
60 секунд защиты. Выбирайте только папки загрузок, внутри них учитываются
любые записи. Игра в фоне и музыка могут удерживать паузу. Воспроизведение
без медиасеанса и загрузки без видимых записей могут быть пропущены.
При необходимости поставьте автоматику на паузу. После окончания активности
отсчёт начинается заново. Возвращение к работе восстанавливает прежний режим
и профиль из автоматического Эко. Ручной выбор остаётся активным.

«Эко» → «Защищённые приложения» исключает процессы из предложения закрыть
окна. Введите имена через точку с запятой или выберите файлы кнопкой + EXE.
Имена для уведомлений тоже защищены. Программа проверяет наличие процессов,
качество соединения VPN не проверяется. При ручном переходе в Эко вы сами
отмечаете окна. «Ухожу» может выключить экран и звук до выхода из Эко.
Автоматический переход никаких окон не закрывает.

ОБОРУДОВАНИЕ

Тема меняется сразу в «Настройки» → «Язык, тема, версия». Доступны
«Как в Windows», «Светлая» и «Тёмная». Для цвета выберите «Подсветка» →
«Цвет и яркость». Введите HEX (#E0591E), RGB или выберите образец.
Нажмите «Сохранить», затем «Применить».

«Настройки» → «Оборудование» позволяет выбрать контроллер для этого ПК.
Внешние программы необязательны. Не управляйте одной зоной из двух программ.
В запущенном Fan Control укажите три готовых профиля и профиль возврата
из папки Configurations. Проверяйте обороты в Fan Control. При работающем
GCC подключение Fan Control заблокировано. Для OpenRGB включите локальный
сервер SDK (127.0.0.1, порт 6742) и режим Direct на выбранном устройстве.
Перед удалением выберите «Вернуть управление» при запущенном контроллере.
Если восстановление недоступно, проверьте настройки в его программе вручную.

«Подсветка» → «Источник RGB» → Windows Dynamic Lighting выбирает общую зону.
По умолчанию используется только совместимая плата GIGABYTE. Для других
устройств включите динамическое освещение в Windows и выберите устройство
вручную. Возможности цвета, яркости и возврата эффектов зависят от устройства.
Не выбирайте ту же зону сразу в двух утилитах. Для других устройств Windows
нужен PowerMenu Lighting 1.3. Пакет устанавливается отдельно из «Эко и ночь»
с подтверждением Windows. Его установка заменяет более ранний модуль.
«Применить» сохраняет освещение и включает весь пользовательский профиль.
«Выключить всё» действует до отмены, в том числе после смены режима.
Ночное расписание работает по местным часам.

Для Palit 1569:F330 используется ThunderMaster 4.17. Утилита перезапускается
при изменении подсветки. Яркость дисплея ID-COOLING RLCD 1.5 управляется
по USB. Минимальный уровень может оставлять слабое свечение.
«Охлаждение» поддерживает проверенную версию GCC на B850M EAGLE WIFI6E ICE.
После установки отдельного помощника и включения синхронизации доступны
«Тихо», «Нормально», «Максимум» и «Авто». Перезапуск GCC может менять
обороты помпы. Сохраните работу в утилите заранее. Оставьте интеграции
выключенными, если перезапуск мешает вашим настройкам.

«Мониторинг» показывает нагрузку, периоды работы, расходы и графики.
Без датчика выводится «нет данных». Для AMD и Intel используются доступные
счётчики Windows и опубликованные датчики LibreHardwareMonitor или
OpenHardwareMonitor. На ПК с несколькими GPU нагрузка может отражать самую
занятую группу движков. Встроенный расчёт энергии использует счётчик NVIDIA
и оценку остальных компонентов, по умолчанию 60 Вт. Без счётчика задайте
среднюю мощность всего ПК вручную. В «Расчёте» укажите свой тариф в ₽/кВт·ч.
Внешний монитор не учитывается. Прогноз требует хотя бы суток данных.

ДАННЫЕ И УДАЛЕНИЕ

«Доп. настройки» содержат журнал, расположение, выключение с подтверждением,
исходную схему Windows и перенос профилей. Для старых установок при неизвестной
исходной схеме предлагается «Сбалансированная». Импорт в Обычном заменяет
профили с созданием локального резерва. Экспорт включает названия профилей.
Не публикуйте папку настроек. Проверка обновлений обращается к GitHub
только при нажатии «Проверить версию».

Перед удалением восстановите схему Windows и отключите автозапуск. При
необходимости отключите синхронизацию GCC и удалите помощника в «Охлаждении».
Закройте приложение. Удалите MSI и отдельный PowerMenu Lighting через
«Установленные приложения». Для ZIP достаточно убрать распакованную папку.
Пользовательские настройки, история и схемы питания сохраняются.

ENGLISH

Exit any previous version using the tray icon. Back up %LOCALAPPDATA%\PowerMenuRU
before trying v7.1. All editions share local settings. If v7 is already running,
opening a second instance will bring up the existing menu.

Extract the ZIP and run PowerMenu.exe, or install the per-user MSI and open
PowerMenu Universal from Start. Choose one edition. The binaries are unsigned.
Check the source and SHA-256 before use. The main program runs as a regular user.

Press Ctrl + Alt + F10 on a new PC. Existing shortcuts are preserved.
Use the mouse or arrows and Enter. Esc hides the menu. Use the tray icon to
exit. Open Settings → Startup & keys for sign-in and shortcuts. Choose Settings →
Language & theme. Windows, Light and Dark apply immediately.
Language changes take effect immediately. Close open dialogs, right-click
the tray icon and select Restart to relaunch PowerMenu in the background.
You will be asked to confirm cancellation of a pending shutdown timer.
GitHub is queried only when
you click Check for updates. No warranty to the extent permitted by law.

Turbo favors speed. Normal balances power and performance. Eco saves energy.
The default display timeouts are 30, 10 and 1 minute. Normal sleeps after 45
minutes. Turbo and Eco have no sleep timeout. Zero means never. These settings
also affect battery use. Windows policies and low battery actions still apply.
Profile → Create copies the selected profile. Edit CPU limits, boost, energy,
timers and supported NVIDIA options. Activate switches to that profile.

Auto Eco defaults to off with a 30-minute delay. Mouse, keyboard and XInput
activity, Windows media sessions, listed games and download signals can defer it.
Music may count as playback. Unlisted games and media without a session can be
missed. Configure games and download folders under Advanced → Activity.
All writes in selected folders count and have a 60-second grace period.
Pause automation for unrecognized workloads. Manual mode choices take priority.
After automatic Eco, activity restores the previous mode and profile.

In Eco add protected process names separated by semicolons or select EXE files.
Monitored apps are protected too. Only process presence is checked. You choose
which windows receive a close request. Automatic Eco never closes windows.
Away can turn off the display and mute sound until you leave Eco.

Lighting → Color & brightness accepts HEX (#E0591E), RGB or a swatch.
Save the color, then select Apply. Settings → Hardware offers optional
connections to running Fan Control (three JSON presets and a return profile
in Configurations) and OpenRGB (Direct mode, loopback SDK port 6742).
Use one controller per device. Check RPM in Fan Control. Before removal,
select Restore control while the controller is running.
Lighting → RGB device → Windows Dynamic Lighting selects one shared zone. Other Windows Dynamic Lighting
devices require PowerMenu Lighting 1.3 and Windows lighting permissions.
Color, brightness and effect restoration depend on hardware. Apply activates
the whole custom profile. Lights out stays active until canceled.
Lighting and fan helpers are optional and require separate approval.
Palit 1569:F330 integration restarts ThunderMaster 4.17. ID-COOLING RLCD 1.5
uses USB. Minimum brightness can leave a faint glow. Cooling supports a
verified GCC version on B850M EAGLE WIFI6E ICE. Switching presets restarts
GCC and may change pump speed. Keep integrations off if restarts are unsafe.

Monitor reads available sensors. AMD and Intel support depends on Windows
GPU engine counters or published LibreHardwareMonitor/OpenHardwareMonitor data.
The busiest engine may belong to another GPU. Estimated energy uses an NVIDIA
energy counter plus other components (60 W default) or your manual wall power.
Set the electricity rate in RUB per kWh. Forecasts need 24 hours of data.
Advanced includes history, profiles transfer, menu position, shutdown with
confirmation and Windows plan restore. Older installations may offer Balanced.

Before removing, restore the Windows plan, disable startup, remove any GCC
helper in Cooling and exit the app. Uninstall the MSI and optional Lighting
package through Windows Installed apps, or remove the extracted ZIP folder.
Local settings, history and Windows power plans are retained.
