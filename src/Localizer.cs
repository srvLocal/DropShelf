using System;
using System.Collections.Generic;
using System.Globalization;

namespace DropShelf
{
    public static class Localizer
    {
        private static string _activeLanguage = "ru";

        private static readonly Dictionary<string, string> Ru = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "app.subtitle", "Плавающая полка для перетаскивания файлов" },
            { "window.settings_title", "DropShelf — Настройки" },
            { "status.active", "Активен" },
            { "status.paused", "На паузе" },
            { "tray.active_tooltip", "DropShelf — Активен" },
            { "tray.paused_tooltip", "DropShelf — На паузе" },
            { "tray.timed_pause_tooltip", "DropShelf — Пауза ({0} мин)" },
            { "tray.status_timed_pause", "Пауза · {0} мин" },
            { "tray.open_shelf", "Открыть полку" },
            { "tray.settings", "Настройки…" },
            { "tray.pause", "Пауза" },
            { "tray.pause_for", "Пауза на…" },
            { "tray.pause_15m", "15 минут" },
            { "tray.pause_30m", "30 минут" },
            { "tray.pause_1h", "1 час" },
            { "tray.resume", "Возобновить" },
            { "tray.autostart", "Автозапуск с Windows" },
            { "tray.check_updates", "Проверить обновления" },
            { "tray.update_available", "Доступна версия {0}" },
            { "tray.exit", "Выход" },
            { "lang.auto", "Авто" },
            { "lang.ru", "RU" },
            { "lang.en", "EN" },
            { "theme.auto", "Авто" },
            { "theme.dark", "Тёмная" },
            { "theme.light", "Светлая" },
            { "theme.tooltip", "Тема: {0} (нажмите для смены)" },

            { "tab.general", "Основные" },
            { "tab.shelf", "Полка" },
            { "tab.games", "Игры" },

            { "card.system", "Система" },
            { "card.hotkeys", "Быстрые клавиши" },
            { "card.shortcuts", "Горячие клавиши (нажмите для смены)" },
            { "card.triggers", "Как вызывать полку" },
            { "card.behavior", "Поведение полки" },
            { "card.game_protection", "Защита в играх" },
            { "card.exclusions", "Исключения для игр и приложений" },

            { "general.autostart.title", "Запускать вместе с Windows" },
            { "general.autostart.sub", "Утилита стартует тихо в области уведомлений" },
            { "general.tray_icon.title", "Показывать иконку в трее" },
            { "general.tray_icon.sub", "Если скрыть — открывайте через хоткей или повторный запуск" },
            { "general.quick_hotkeys.title", "Глобальные горячие клавиши" },
            { "general.quick_hotkeys.sub", "Позволяет открывать полку и включать паузу с клавиатуры" },

            { "hotkey.press_keys", "Нажмите клавиши…" },
            { "hotkey.tooltip", "Нажмите для смены (Esc — отмена, ПКМ — сброс)" },
            { "hotkey.open_desc", "Открыть / создать полку" },
            { "hotkey.pause_desc", "Пауза / возобновить" },
            { "hotkey.settings_desc", "Открыть окно настроек" },

            { "banner.title", "Полка DropShelf готова к работе" },
            { "banner.sub", "Потрясите файл при перетаскивании или подведите к краю" },
            { "banner.test_hint", "Открыть" },

            { "shelf.shake.title", "Встряхивание при перетаскивании" },
            { "shelf.shake.sub", "Потрясите мышь с зажатым файлом — полка появится рядом" },
            { "shelf.edge.title", "Вызов у края экрана" },
            { "shelf.edge.sub", "Удерживайте файл у левого или правого края монитора" },
            { "shelf.edge_side", "Край экрана" },
            { "edge.right", "Справа" },
            { "edge.left", "Слева" },
            { "edge.both", "Оба" },
            { "shelf.edge_delay", "Задержка края" },
            { "shelf.sensitivity", "Чувствительность" },
            { "sens.low", "Низкая" },
            { "sens.mid", "Средняя" },
            { "sens.high", "Высокая" },
            { "unit.ms", "мс" },

            { "shelf.autoclose.title", "Закрывать после вытаскивания" },
            { "shelf.autoclose.sub", "Незакреплённая полка прячется после сброса файлов" },
            { "shelf.autohide_empty.title", "Прятать пустую полку" },
            { "shelf.autohide_empty.sub", "Убирает пустое окно, если ничего не положили" },
            { "shelf.topmost.title", "Всегда поверх всех окон" },
            { "shelf.topmost.sub", "Полка остаётся видимой над браузером и Проводником" },

            { "shelf.drop_here", "Бросьте файлы сюда" },
            { "shelf.drop_hint", "или вставьте через Ctrl + V" },
            { "shelf.drop_release", "Отпустите, чтобы добавить" },
            { "shelf.drag_all", "Перетащить все ({0})" },
            { "shelf.copy", "Копировать" },
            { "shelf.copied", "Готово ✓" },
            { "shelf.zip", "ZIP" },
            { "shelf.zipped", "ZIP ✓" },
            { "shelf.clear", "Очистить" },
            { "shelf.folder", "Папка" },
            { "shelf.text_note", "Заметка" },
            { "shelf.image_clip", "Изображение" },
            { "shelf.items_one", "{0} элемент" },
            { "shelf.items_few", "{0} элемента" },
            { "shelf.items_many", "{0} элементов" },
            { "shelf.pin_tooltip", "Закрепить полку" },
            { "shelf.close_tooltip", "Закрыть полку" },
            { "shelf.zip_empty", "Нет доступных файлов для архивации." },
            { "shelf.zip_error", "Не удалось создать ZIP-архив:\n{0}" },

            { "general.fullscreen.title", "Автопауза в полноэкранном режиме" },
            { "general.fullscreen.sub", "Не мешает в играх, фильмах и презентациях" },
            { "general.autogames.title", "Автоопределение игр" },
            { "general.autogames.sub", "Steam, Epic, Riot и др. — добавляет игры сам" },

            { "excl.empty", "Пока пусто — игры добавятся сами или нажми «Найти игры»" },
            { "excl.auto_badge", "авто" },
            { "excl.scan", "Найти игры" },
            { "excl.running", "+ Из запущенных" },
            { "excl.manual", "+ Вручную" },

            { "footer.open_shelf", "Открыть полку" },
            { "footer.close", "Закрыть" },
            { "footer.updates", "Обновления" },
            { "footer.profile", "Профиль ▾" },
            { "profile.export", "Экспорт настроек…" },
            { "profile.import", "Импорт настроек…" },
            { "profile.reset", "Сбросить по умолчанию" },
            { "profile.exit", "Выйти из DropShelf" },
            { "profile.export_title", "Экспорт настроек DropShelf" },
            { "profile.import_title", "Импорт настроек DropShelf" },
            { "profile.file_filter", "Настройки DropShelf (*.json)|*.json|Все файлы (*.*)|*.*" },
            { "profile.export_ok", "Настройки успешно сохранены." },
            { "profile.import_ok", "Настройки успешно загружены." },
            { "profile.import_err", "Не удалось загрузить файл настроек:\n{0}" },
            { "profile.reset_confirm", "Сбросить все настройки DropShelf к значениям по умолчанию?" },

            { "update.checking", "Проверка…" },
            { "update.latest", "Установлена последняя версия (v{0})." },
            { "update.available", "Доступна новая версия {0}!\nОткрыть страницу загрузки на GitHub?" },
            { "update.unavailable", "Не удалось проверить обновления (релиз ещё не опубликован или нет сети)." },
            { "update.banner_text", "Доступна новая версия {0}" },
            { "update.download", "Скачать" },
            { "toast.auto_game_added", "Игра {0} автоматически добавлена в исключения" },

            { "setup.title_install", "Установка DropShelf" },
            { "setup.title_update", "Обновление DropShelf" },
            { "setup.subtitle", "Плавающая полка для файлов · SystemFix" },
            { "setup.path_label", "Папка установки" },
            { "setup.opt_shortcut", "Создать ярлык в меню «Пуск»" },
            { "setup.opt_autostart", "Запускать вместе с Windows" },
            { "setup.opt_launch", "Запустить после установки" },
            { "setup.btn_install", "Установить" },
            { "setup.btn_update", "Обновить" },
            { "setup.btn_cancel", "Отмена" },
            { "setup.done_install", "DropShelf успешно установлен!" },
            { "setup.done_update", "DropShelf успешно обновлён!" },
            { "setup.error_title", "Ошибка установки" },
            { "uninstall.title", "Удаление DropShelf" },
            { "uninstall.confirm", "Удалить DropShelf с этого компьютера?" },
            { "uninstall.remove_settings", "Также удалить мои настройки и исключения" },
            { "uninstall.btn_remove", "Удалить" },
            { "uninstall.done", "DropShelf удалён." },

            { "dlg.scan.title", "Найденные игры" },
            { "dlg.scan.hint", "Отметь игры, которые нужно добавить в исключения:" },
            { "dlg.scan.empty", "Новых игр не найдено (или они уже в списке исключений)." },
            { "dlg.scan.uncheck_all", "Снять все" },
            { "dlg.scan.check_all", "Выбрать все" },
            { "dlg.scan.add_selected", "Добавить выбранные" },
            { "dlg.running.title", "Выберите запущенное приложение" },
            { "dlg.add", "Добавить" },
            { "dlg.cancel", "Отмена" },
            { "dlg.manual.title", "Добавить исключение" },
            { "dlg.manual.hint", "Имя процесса (например, cs2.exe):" },
            { "dlg.manual.browse", "Обзор..." },
            { "dlg.manual.file_title", "Выберите исполняемый файл" },
            { "dlg.manual.file_filter", "Программы (*.exe)|*.exe|Все файлы (*.*)|*.*" },

            { "error.unexpected", "Произошла непредвиденная ошибка DropShelf:\n{0}" }
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "app.subtitle", "Floating drag-and-drop shelf for Windows" },
            { "window.settings_title", "DropShelf — Settings" },
            { "status.active", "Active" },
            { "status.paused", "Paused" },
            { "tray.active_tooltip", "DropShelf — Active" },
            { "tray.paused_tooltip", "DropShelf — Paused" },
            { "tray.timed_pause_tooltip", "DropShelf — Paused ({0}m left)" },
            { "tray.status_timed_pause", "Paused · {0}m left" },
            { "tray.open_shelf", "Open shelf" },
            { "tray.settings", "Settings…" },
            { "tray.pause", "Pause" },
            { "tray.pause_for", "Pause for…" },
            { "tray.pause_15m", "15 minutes" },
            { "tray.pause_30m", "30 minutes" },
            { "tray.pause_1h", "1 hour" },
            { "tray.resume", "Resume" },
            { "tray.autostart", "Launch at startup" },
            { "tray.check_updates", "Check for updates" },
            { "tray.update_available", "Update available ({0})" },
            { "tray.exit", "Exit" },
            { "lang.auto", "Auto" },
            { "lang.ru", "RU" },
            { "lang.en", "EN" },
            { "theme.auto", "Auto" },
            { "theme.dark", "Dark" },
            { "theme.light", "Light" },
            { "theme.tooltip", "Theme: {0} (click to switch)" },

            { "tab.general", "General" },
            { "tab.shelf", "Shelf" },
            { "tab.games", "Games" },

            { "card.system", "System" },
            { "card.hotkeys", "Quick Hotkeys" },
            { "card.shortcuts", "Hotkeys (click to rebind)" },
            { "card.triggers", "Shelf Triggers" },
            { "card.behavior", "Shelf Behavior" },
            { "card.game_protection", "Game Protection" },
            { "card.exclusions", "Game & App Exclusions" },

            { "general.autostart.title", "Launch at Windows startup" },
            { "general.autostart.sub", "Starts silently in the system tray" },
            { "general.tray_icon.title", "Show tray icon" },
            { "general.tray_icon.sub", "When hidden, reopen via hotkey or relaunching DropShelf" },
            { "general.quick_hotkeys.title", "Global quick hotkeys" },
            { "general.quick_hotkeys.sub", "Summon the shelf, pause, or open settings from the keyboard" },

            { "hotkey.press_keys", "Press keys…" },
            { "hotkey.tooltip", "Click to rebind (Esc cancels, right-click resets)" },
            { "hotkey.open_desc", "Open / spawn a shelf" },
            { "hotkey.pause_desc", "Pause / resume" },
            { "hotkey.settings_desc", "Open settings window" },

            { "banner.title", "DropShelf is ready to catch files" },
            { "banner.sub", "Shake while dragging or hold against a screen edge" },
            { "banner.test_hint", "Open" },

            { "shelf.shake.title", "Shake while dragging" },
            { "shelf.shake.sub", "Wiggle mouse while holding a file to summon a shelf" },
            { "shelf.edge.title", "Screen edge trigger" },
            { "shelf.edge.sub", "Hold a dragged file near the left or right screen edge" },
            { "shelf.edge_side", "Screen edge" },
            { "edge.right", "Right" },
            { "edge.left", "Left" },
            { "edge.both", "Both" },
            { "shelf.edge_delay", "Edge delay" },
            { "shelf.sensitivity", "Sensitivity" },
            { "sens.low", "Low" },
            { "sens.mid", "Medium" },
            { "sens.high", "High" },
            { "unit.ms", "ms" },

            { "shelf.autoclose.title", "Close after dragging out" },
            { "shelf.autoclose.sub", "Unpinned shelves hide once items are dropped elsewhere" },
            { "shelf.autohide_empty.title", "Auto-hide empty shelf" },
            { "shelf.autohide_empty.sub", "Dismisses an empty shelf if nothing is dropped" },
            { "shelf.topmost.title", "Always on top" },
            { "shelf.topmost.sub", "Keep shelves floating above browsers and File Explorer" },

            { "shelf.drop_here", "Drop files here" },
            { "shelf.drop_hint", "or press Ctrl + V to paste" },
            { "shelf.drop_release", "Release to add items" },
            { "shelf.drag_all", "Drag all ({0})" },
            { "shelf.copy", "Copy" },
            { "shelf.copied", "Copied ✓" },
            { "shelf.zip", "ZIP" },
            { "shelf.zipped", "ZIP ✓" },
            { "shelf.clear", "Clear" },
            { "shelf.folder", "Folder" },
            { "shelf.text_note", "Note" },
            { "shelf.image_clip", "Image" },
            { "shelf.items_one", "{0} item" },
            { "shelf.items_few", "{0} items" },
            { "shelf.items_many", "{0} items" },
            { "shelf.pin_tooltip", "Pin shelf" },
            { "shelf.close_tooltip", "Close shelf" },
            { "shelf.zip_empty", "No available files to archive." },
            { "shelf.zip_error", "Could not create ZIP archive:\n{0}" },

            { "general.fullscreen.title", "Auto-pause in fullscreen" },
            { "general.fullscreen.sub", "Stays out of the way in games, videos, and presentations" },
            { "general.autogames.title", "Auto-detect games" },
            { "general.autogames.sub", "Steam, Epic, Riot, etc. — auto-adds to exclusions" },

            { "excl.empty", "Empty — games are added automatically or click \"Find games\"" },
            { "excl.auto_badge", "auto" },
            { "excl.scan", "Find games" },
            { "excl.running", "+ From running" },
            { "excl.manual", "+ Add manually" },

            { "footer.open_shelf", "Open shelf" },
            { "footer.close", "Close" },
            { "footer.updates", "Updates" },
            { "footer.profile", "Profile ▾" },
            { "profile.export", "Export settings…" },
            { "profile.import", "Import settings…" },
            { "profile.reset", "Reset to defaults" },
            { "profile.exit", "Exit DropShelf" },
            { "profile.export_title", "Export DropShelf settings" },
            { "profile.import_title", "Import DropShelf settings" },
            { "profile.file_filter", "DropShelf Settings (*.json)|*.json|All files (*.*)|*.*" },
            { "profile.export_ok", "Settings exported successfully." },
            { "profile.import_ok", "Settings imported successfully." },
            { "profile.import_err", "Could not import settings file:\n{0}" },
            { "profile.reset_confirm", "Reset all DropShelf settings to their defaults?" },

            { "update.checking", "Checking…" },
            { "update.latest", "You have the latest version (v{0})." },
            { "update.available", "New version {0} is available!\nOpen the GitHub release page?" },
            { "update.unavailable", "Could not check for updates (no release published yet or offline)." },
            { "update.banner_text", "New version {0} is available" },
            { "update.download", "Download" },
            { "toast.auto_game_added", "Game {0} was automatically added to exclusions" },

            { "setup.title_install", "Install DropShelf" },
            { "setup.title_update", "Update DropShelf" },
            { "setup.subtitle", "Floating drag-and-drop file shelf · SystemFix" },
            { "setup.path_label", "Install location" },
            { "setup.opt_shortcut", "Create Start Menu shortcut" },
            { "setup.opt_autostart", "Launch at Windows startup" },
            { "setup.opt_launch", "Launch DropShelf when done" },
            { "setup.btn_install", "Install" },
            { "setup.btn_update", "Update" },
            { "setup.btn_cancel", "Cancel" },
            { "setup.done_install", "DropShelf installed successfully!" },
            { "setup.done_update", "DropShelf updated successfully!" },
            { "setup.error_title", "Installation Error" },
            { "uninstall.title", "Uninstall DropShelf" },
            { "uninstall.confirm", "Remove DropShelf from this computer?" },
            { "uninstall.remove_settings", "Also remove my settings and exclusions" },
            { "uninstall.btn_remove", "Uninstall" },
            { "uninstall.done", "DropShelf has been removed." },

            { "dlg.scan.title", "Discovered Games" },
            { "dlg.scan.hint", "Select the games to add to exclusions:" },
            { "dlg.scan.empty", "No new games found (or they are already excluded)." },
            { "dlg.scan.uncheck_all", "Uncheck all" },
            { "dlg.scan.check_all", "Check all" },
            { "dlg.scan.add_selected", "Add selected" },
            { "dlg.running.title", "Select a running application" },
            { "dlg.add", "Add" },
            { "dlg.cancel", "Cancel" },
            { "dlg.manual.title", "Add exclusion" },
            { "dlg.manual.hint", "Process name (e.g., cs2.exe):" },
            { "dlg.manual.browse", "Browse..." },
            { "dlg.manual.file_title", "Select executable" },
            { "dlg.manual.file_filter", "Programs (*.exe)|*.exe|All files (*.*)|*.*" },

            { "error.unexpected", "Unexpected DropShelf error:\n{0}" }
        };

        public static string ActiveLanguage
        {
            get { return _activeLanguage; }
        }

        public static string NormalizeLanguageSetting(string raw)
        {
            if (string.Equals(raw, "ru", StringComparison.OrdinalIgnoreCase)) return "ru";
            if (string.Equals(raw, "en", StringComparison.OrdinalIgnoreCase)) return "en";
            return "Auto";
        }

        public static string ResolveLanguage(string setting, string uiCultureTwoLetterIso)
        {
            string norm = NormalizeLanguageSetting(setting);
            if (norm == "ru" || norm == "en") return norm;
            return string.Equals(uiCultureTwoLetterIso, "ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en";
        }

        public static void SetLanguage(string setting)
        {
            string iso = "en";
            try
            {
                iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            }
            catch
            {
                iso = "en";
            }
            _activeLanguage = ResolveLanguage(setting, iso);
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            Dictionary<string, string> primary = _activeLanguage == "ru" ? Ru : En;
            Dictionary<string, string> fallback = _activeLanguage == "ru" ? En : Ru;
            string value;
            if (primary.TryGetValue(key, out value)) return value;
            if (fallback.TryGetValue(key, out value)) return value;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(key), args);
        }

        public static string FormatItemCount(int count)
        {
            if (_activeLanguage == "ru")
            {
                int mod100 = count % 100;
                int mod10 = count % 10;
                if (mod100 >= 11 && mod100 <= 14) return F("shelf.items_many", count);
                if (mod10 == 1) return F("shelf.items_one", count);
                if (mod10 >= 2 && mod10 <= 4) return F("shelf.items_few", count);
                return F("shelf.items_many", count);
            }
            return count == 1 ? F("shelf.items_one", count) : F("shelf.items_many", count);
        }

        public static ICollection<string> GetKeys(string lang)
        {
            return string.Equals(lang, "ru", StringComparison.OrdinalIgnoreCase) ? Ru.Keys : En.Keys;
        }
    }
}
