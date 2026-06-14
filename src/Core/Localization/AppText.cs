using System;
using System.Collections.Generic;
using System.Globalization;
using AiteProfiles.Core.Configuration;

namespace AiteProfiles.Core.Localization;

public static class AppText
{
    private static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Common.Ok"] = "OK",
        ["Common.Save"] = "Save",
        ["Common.Cancel"] = "Cancel",
        ["Common.Text"] = "Text",
        ["Common.Json"] = "JSON",

        ["Settings.Title"] = "Settings",
        ["Settings.Language"] = "Language",
        ["Settings.RestartNote"] = "Language changes are saved immediately and applied after restart.",
        ["Settings.SavedRestart"] = "Language saved. Restart the application to apply the new UI language.",
        ["Settings.Language.System"] = "System",
        ["Settings.Language.Russian"] = "Russian",
        ["Settings.Language.Ukrainian"] = "Ukrainian",

        ["Main.Title"] = "Chrome Profiles",
        ["Main.SearchPlaceholder"] = "Search by profile, name, or email...",
        ["Main.Favorite.Add"] = "Add to Favorites",
        ["Main.Favorite.Remove"] = "Remove from Favorites",
        ["Main.Error.OpenProfile"] = "Failed to Open Profile",
        ["Main.Error.OpenProfiles"] = "Failed to Open Profiles",
        ["Main.Error.OpenFolder"] = "Failed to Open Folder",
        ["Main.Chrome"] = "Chrome",
        ["Main.Email"] = "Email",
        ["Main.NoEmail"] = "This profile has no email address.",
        ["Main.RefreshFailed"] = "Refresh Failed",
        ["Main.Favorites"] = "Favorites",
        ["Main.Farm"] = "Farm",
        ["Main.Tags"] = "Tags",
        ["Main.FavoritesSaveFailed"] = "Failed to save favorites.{0}{0}{1}",

        ["Tabs.All"] = "All",
        ["Tabs.Favorites"] = "Favorites",
        ["Tabs.Farm"] = "Farm",
        ["Tabs.Scan"] = "Scan",

        ["Grid.Profile"] = "Profile",
        ["Grid.Time"] = "Time",
        ["Grid.TagsInfo"] = "Tags and Info",
        ["Grid.Menu.Open"] = "Open",
        ["Grid.Menu.OpenSelected"] = "Open Selected",
        ["Grid.Menu.Incognito"] = "Open Incognito",
        ["Grid.Menu.EditTags"] = "Edit tags...",
        ["Grid.Menu.ManageCategories"] = "Add to category...",
        ["Grid.Menu.Drive"] = "Google Drive",
        ["Grid.Menu.Account"] = "Account Settings",
        ["Grid.Menu.Compose"] = "Compose Email",
        ["Grid.Menu.CopyEmail"] = "Copy Email",
        ["Grid.Menu.ProfileFolder"] = "Profile Folder",
        ["Grid.Menu.CreateProfile"] = "Create Profile",

        ["QuickLink.Placeholder"] = "Search or run command... (Ctrl+L)",
        ["QuickLink.Status.Locked"] = "Link Locked",
        ["QuickLink.Status.Rotation"] = "Rotation Active",
        ["QuickLink.Tooltip.Lock"] = "Lock Link (Always keep this link)",
        ["QuickLink.Tooltip.Rotation"] = "Rotation Mode (Launch in next available profile)",
        ["QuickLink.Tooltip.Manage"] = "Manage Links (Import: Shift+Ctrl+V)",
        ["QuickLink.Menu.Add"] = "Add Link",
        ["QuickLink.Menu.Edit"] = "Edit Selected",
        ["QuickLink.Menu.Import"] = "Import",
        ["QuickLink.Menu.Export"] = "Export",
        ["QuickLink.Menu.Settings"] = "Settings",
        ["QuickLink.Start"] = "Launch",
        ["QuickLink.StartTooltip"] = "Launch link in selected profile (Enter)",
        ["QuickLink.StartTooltipMulti"] = "Launch link in {0} selected profiles (Enter)",
        ["QuickLink.StartTextMulti"] = "Launch ({0})",
        ["QuickLink.StartNextSlot"] = "Next Slot",
        ["QuickLink.StartNextSlotTooltip"] = "Launch link in the next available rotation profile (Enter)",
        ["QuickLink.Unlock"] = "Unlock quick link",
        ["QuickLink.Lock"] = "Lock quick link",
        ["QuickLink.Rotation.Enable"] = "Enable rotation",
        ["QuickLink.Rotation.Disable"] = "Disable rotation",
        ["QuickLink.Rotation.LockRequired"] = "Enable Lock to use rotation",
        ["QuickLink.InvalidBeforeLock"] = "Enter or select a valid quick link before locking.",
        ["QuickLink.EditRequired"] = "Select or enter a quick link to edit.",
        ["QuickLink.Title"] = "Quick Link",

        ["SnippetEditor.Title"] = "Quick Link Editor",
        ["SnippetEditor.LinkName"] = "Link Name",
        ["SnippetEditor.LinkNamePlaceholder"] = "e.g. Gemini, ChatGPT, Google Search",
        ["SnippetEditor.Categories"] = "Categories / Tags",
        ["SnippetEditor.TagsPlaceholder"] = "Enter tags (e.g. AI, Work, Search)",
        ["SnippetEditor.Add"] = "Add",
        ["SnippetEditor.CurrentTags"] = "Current tags",
        ["SnippetEditor.Urls"] = "Web Addresses (URLs)",
        ["SnippetEditor.UrlsHeader"] = "Launch these URLs",

        ["Dialog.TagsPlaceholder"] = "tag1, tag2, tag3",
        ["Dialog.AddToCategory"] = "Add to category",

        ["Import.Title"] = "Import",
        ["Export.Title"] = "Export",
        ["SmartTerminal.Title"] = "Smart Terminal",
        ["Snippet.Direct"] = "Direct Link",
        ["Snippet.Group"] = "Link Group",

        ["App.StartupFailed"] = "Application startup failed.{0}{0}{1}",
        ["App.ChromeMissing"] = "Google Chrome was not found on this computer.\n\nInstall Google Chrome and start the application again.\nDownload: https://www.google.com/chrome/",
        ["App.SingleInstanceFailed"] = "Failed to initialize single-instance mode.{0}{0}{1}",
        ["App.HotkeyUnavailable"] = "Global hotkey {0} could not be registered.\nIt may already be in use by another application.",
        ["App.CredentialUnavailable"] = "Windows Credential Manager is unavailable.\n\nThe API token will be regenerated on every restart, which will break existing n8n integrations.\n\nMake sure the application is not running as a system service.",
        ["App.HttpStartFailed"] = "Failed to start the n8n HTTP integration on port {0}.\nCheck whether the port is already in use by another application.\nThe token is stored in Windows Credential Manager: {1}",
        ["App.ApplicationError"] = "Application Error",

        ["Tray.Open"] = "Open",
        ["Tray.Hide"] = "Hide",
        ["Tray.About"] = "About",
        ["Tray.Close"] = "Close",
        ["MainWindow.TrayUnavailable"] = "System tray icon is unavailable.\n\nChecked icon paths:\n{0}\n{1}\n\nThe app will continue without tray integration.",
    };

    private static readonly IReadOnlyDictionary<string, string> Russian = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Common.Ok"] = "ОК",
        ["Common.Save"] = "Сохранить",
        ["Common.Cancel"] = "Отмена",
        ["Common.Text"] = "Текст",
        ["Common.Json"] = "JSON",

        ["Settings.Title"] = "Настройки",
        ["Settings.Language"] = "Язык",
        ["Settings.RestartNote"] = "Изменение языка сохраняется сразу и применяется после перезапуска.",
        ["Settings.SavedRestart"] = "Язык сохранён. Перезапустите приложение, чтобы применить новый язык интерфейса.",
        ["Settings.Language.System"] = "Системный",
        ["Settings.Language.Russian"] = "Русский",
        ["Settings.Language.Ukrainian"] = "Українська",

        ["Main.Title"] = "Профили Chrome",
        ["Main.SearchPlaceholder"] = "Поиск по профилю, имени или email...",
        ["Main.Favorite.Add"] = "Добавить в избранное",
        ["Main.Favorite.Remove"] = "Убрать из избранного",
        ["Main.Error.OpenProfile"] = "Не удалось открыть профиль",
        ["Main.Error.OpenProfiles"] = "Не удалось открыть профили",
        ["Main.Error.OpenFolder"] = "Не удалось открыть папку",
        ["Main.Chrome"] = "Chrome",
        ["Main.Email"] = "Email",
        ["Main.NoEmail"] = "У этого профиля нет адреса email.",
        ["Main.RefreshFailed"] = "Ошибка обновления",
        ["Main.Favorites"] = "Избранное",
        ["Main.Farm"] = "Фарм",
        ["Main.Tags"] = "Теги",
        ["Main.FavoritesSaveFailed"] = "Не удалось сохранить избранное.{0}{0}{1}",

        ["Tabs.All"] = "Все",
        ["Tabs.Favorites"] = "Избранное",
        ["Tabs.Farm"] = "Фарм",
        ["Tabs.Scan"] = "Сканировать",

        ["Grid.Profile"] = "Профиль",
        ["Grid.Time"] = "Время",
        ["Grid.TagsInfo"] = "Теги и данные",
        ["Grid.Menu.Open"] = "Открыть",
        ["Grid.Menu.OpenSelected"] = "Открыть выбранные",
        ["Grid.Menu.Incognito"] = "Открыть в инкогнито",
        ["Grid.Menu.EditTags"] = "Изменить теги...",
        ["Grid.Menu.ManageCategories"] = "Добавить в категорию...",
        ["Grid.Menu.Drive"] = "Google Диск",
        ["Grid.Menu.Account"] = "Настройки аккаунта",
        ["Grid.Menu.Compose"] = "Написать письмо",
        ["Grid.Menu.CopyEmail"] = "Скопировать email",
        ["Grid.Menu.ProfileFolder"] = "Папка профиля",
        ["Grid.Menu.CreateProfile"] = "Создать профиль",

        ["QuickLink.Placeholder"] = "Поиск или запуск команды... (Ctrl+L)",
        ["QuickLink.Status.Locked"] = "Ссылка закреплена",
        ["QuickLink.Status.Rotation"] = "Ротация активна",
        ["QuickLink.Tooltip.Lock"] = "Закрепить ссылку (всегда использовать эту ссылку)",
        ["QuickLink.Tooltip.Rotation"] = "Режим ротации (запускать в следующем доступном профиле)",
        ["QuickLink.Tooltip.Manage"] = "Управление ссылками (импорт: Shift+Ctrl+V)",
        ["QuickLink.Menu.Add"] = "Добавить ссылку",
        ["QuickLink.Menu.Edit"] = "Изменить выбранную",
        ["QuickLink.Menu.Import"] = "Импорт",
        ["QuickLink.Menu.Export"] = "Экспорт",
        ["QuickLink.Menu.Settings"] = "Настройки",
        ["QuickLink.Start"] = "Запуск",
        ["QuickLink.StartTooltip"] = "Запустить ссылку в выбранном профиле (Enter)",
        ["QuickLink.StartTooltipMulti"] = "Запустить ссылку в {0} выбранных профилях (Enter)",
        ["QuickLink.StartTextMulti"] = "Запуск ({0})",
        ["QuickLink.StartNextSlot"] = "Следующий слот",
        ["QuickLink.StartNextSlotTooltip"] = "Запустить ссылку в следующем профиле ротации (Enter)",
        ["QuickLink.Unlock"] = "Снять закрепление ссылки",
        ["QuickLink.Lock"] = "Закрепить ссылку",
        ["QuickLink.Rotation.Enable"] = "Включить ротацию",
        ["QuickLink.Rotation.Disable"] = "Выключить ротацию",
        ["QuickLink.Rotation.LockRequired"] = "Сначала включите закрепление для ротации",
        ["QuickLink.InvalidBeforeLock"] = "Перед закреплением введите или выберите корректную ссылку.",
        ["QuickLink.EditRequired"] = "Выберите или введите quick link для редактирования.",
        ["QuickLink.Title"] = "Quick Link",

        ["SnippetEditor.Title"] = "Редактор quick link",
        ["SnippetEditor.LinkName"] = "Название ссылки",
        ["SnippetEditor.LinkNamePlaceholder"] = "например: Gemini, ChatGPT, Google Search",
        ["SnippetEditor.Categories"] = "Категории / теги",
        ["SnippetEditor.TagsPlaceholder"] = "Введите теги (например: AI, Work, Search)",
        ["SnippetEditor.Add"] = "Добавить",
        ["SnippetEditor.CurrentTags"] = "Текущие теги",
        ["SnippetEditor.Urls"] = "Веб-адреса (URL)",
        ["SnippetEditor.UrlsHeader"] = "Запускать эти URL",

        ["Dialog.TagsPlaceholder"] = "tag1, tag2, tag3",
        ["Dialog.AddToCategory"] = "Добавить в категорию",

        ["Import.Title"] = "Импорт",
        ["Export.Title"] = "Экспорт",
        ["SmartTerminal.Title"] = "Smart Terminal",
        ["Snippet.Direct"] = "Прямая ссылка",
        ["Snippet.Group"] = "Группа ссылок",

        ["App.StartupFailed"] = "Не удалось запустить приложение.{0}{0}{1}",
        ["App.ChromeMissing"] = "Google Chrome не найден на этом компьютере.\n\nУстановите Google Chrome и запустите приложение снова.\nСсылка: https://www.google.com/chrome/",
        ["App.SingleInstanceFailed"] = "Не удалось инициализировать режим одного экземпляра.{0}{0}{1}",
        ["App.HotkeyUnavailable"] = "Глобальную горячую клавишу {0} не удалось зарегистрировать.\nВозможно, она уже используется другим приложением.",
        ["App.CredentialUnavailable"] = "Windows Credential Manager недоступен.\n\nAPI-токен будет пересоздаваться при каждом перезапуске, что сломает существующие интеграции n8n.\n\nУбедитесь, что приложение не запущено как системная служба.",
        ["App.HttpStartFailed"] = "Не удалось запустить HTTP-интеграцию n8n на порту {0}.\nПроверьте, не занят ли этот порт другим приложением.\nТокен хранится в Windows Credential Manager: {1}",
        ["App.ApplicationError"] = "Ошибка приложения",

        ["Tray.Open"] = "Открыть",
        ["Tray.Hide"] = "Скрыть",
        ["Tray.About"] = "О программе",
        ["Tray.Close"] = "Закрыть",
        ["MainWindow.TrayUnavailable"] = "Иконка в системном трее недоступна.\n\nПроверенные пути к иконке:\n{0}\n{1}\n\nПриложение продолжит работу без интеграции с треем.",
    };

    private static readonly IReadOnlyDictionary<string, string> Ukrainian = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Common.Ok"] = "ОК",
        ["Common.Save"] = "Зберегти",
        ["Common.Cancel"] = "Скасувати",
        ["Common.Text"] = "Текст",
        ["Common.Json"] = "JSON",

        ["Settings.Title"] = "Налаштування",
        ["Settings.Language"] = "Мова",
        ["Settings.RestartNote"] = "Зміну мови збережено одразу, а застосовано після перезапуску.",
        ["Settings.SavedRestart"] = "Мову збережено. Перезапустіть застосунок, щоб застосувати нову мову інтерфейсу.",
        ["Settings.Language.System"] = "Системна",
        ["Settings.Language.Russian"] = "Русский",
        ["Settings.Language.Ukrainian"] = "Українська",

        ["Main.Title"] = "Профілі Chrome",
        ["Main.SearchPlaceholder"] = "Пошук за профілем, іменем або email...",
        ["Main.Favorite.Add"] = "Додати в обране",
        ["Main.Favorite.Remove"] = "Прибрати з обраного",
        ["Main.Error.OpenProfile"] = "Не вдалося відкрити профіль",
        ["Main.Error.OpenProfiles"] = "Не вдалося відкрити профілі",
        ["Main.Error.OpenFolder"] = "Не вдалося відкрити теку",
        ["Main.Chrome"] = "Chrome",
        ["Main.Email"] = "Email",
        ["Main.NoEmail"] = "У цього профілю немає адреси email.",
        ["Main.RefreshFailed"] = "Помилка оновлення",
        ["Main.Favorites"] = "Обране",
        ["Main.Farm"] = "Фарм",
        ["Main.Tags"] = "Теги",
        ["Main.FavoritesSaveFailed"] = "Не вдалося зберегти обране.{0}{0}{1}",

        ["Tabs.All"] = "Усі",
        ["Tabs.Favorites"] = "Обране",
        ["Tabs.Farm"] = "Фарм",
        ["Tabs.Scan"] = "Сканувати",

        ["Grid.Profile"] = "Профіль",
        ["Grid.Time"] = "Час",
        ["Grid.TagsInfo"] = "Теги та дані",
        ["Grid.Menu.Open"] = "Відкрити",
        ["Grid.Menu.OpenSelected"] = "Відкрити вибрані",
        ["Grid.Menu.Incognito"] = "Відкрити в інкогніто",
        ["Grid.Menu.EditTags"] = "Редагувати теги...",
        ["Grid.Menu.ManageCategories"] = "Додати до категорії...",
        ["Grid.Menu.Drive"] = "Google Диск",
        ["Grid.Menu.Account"] = "Налаштування акаунта",
        ["Grid.Menu.Compose"] = "Написати листа",
        ["Grid.Menu.CopyEmail"] = "Скопіювати email",
        ["Grid.Menu.ProfileFolder"] = "Тека профілю",
        ["Grid.Menu.CreateProfile"] = "Створити профіль",

        ["QuickLink.Placeholder"] = "Пошук або запуск команди... (Ctrl+L)",
        ["QuickLink.Status.Locked"] = "Посилання закріплено",
        ["QuickLink.Status.Rotation"] = "Ротацію ввімкнено",
        ["QuickLink.Tooltip.Lock"] = "Закріпити посилання (завжди використовувати це посилання)",
        ["QuickLink.Tooltip.Rotation"] = "Режим ротації (запускати в наступному доступному профілі)",
        ["QuickLink.Tooltip.Manage"] = "Керування посиланнями (імпорт: Shift+Ctrl+V)",
        ["QuickLink.Menu.Add"] = "Додати посилання",
        ["QuickLink.Menu.Edit"] = "Редагувати вибране",
        ["QuickLink.Menu.Import"] = "Імпорт",
        ["QuickLink.Menu.Export"] = "Експорт",
        ["QuickLink.Menu.Settings"] = "Налаштування",
        ["QuickLink.Start"] = "Запуск",
        ["QuickLink.StartTooltip"] = "Запустити посилання у вибраному профілі (Enter)",
        ["QuickLink.StartTooltipMulti"] = "Запустити посилання у {0} вибраних профілях (Enter)",
        ["QuickLink.StartTextMulti"] = "Запуск ({0})",
        ["QuickLink.StartNextSlot"] = "Наступний слот",
        ["QuickLink.StartNextSlotTooltip"] = "Запустити посилання в наступному профілі ротації (Enter)",
        ["QuickLink.Unlock"] = "Зняти закріплення посилання",
        ["QuickLink.Lock"] = "Закріпити посилання",
        ["QuickLink.Rotation.Enable"] = "Увімкнути ротацію",
        ["QuickLink.Rotation.Disable"] = "Вимкнути ротацію",
        ["QuickLink.Rotation.LockRequired"] = "Спочатку ввімкніть закріплення для ротації",
        ["QuickLink.InvalidBeforeLock"] = "Перед закріпленням введіть або виберіть коректне посилання.",
        ["QuickLink.EditRequired"] = "Виберіть або введіть quick link для редагування.",
        ["QuickLink.Title"] = "Quick Link",

        ["SnippetEditor.Title"] = "Редактор quick link",
        ["SnippetEditor.LinkName"] = "Назва посилання",
        ["SnippetEditor.LinkNamePlaceholder"] = "наприклад: Gemini, ChatGPT, Google Search",
        ["SnippetEditor.Categories"] = "Категорії / теги",
        ["SnippetEditor.TagsPlaceholder"] = "Введіть теги (наприклад: AI, Work, Search)",
        ["SnippetEditor.Add"] = "Додати",
        ["SnippetEditor.CurrentTags"] = "Поточні теги",
        ["SnippetEditor.Urls"] = "Веб-адреси (URL)",
        ["SnippetEditor.UrlsHeader"] = "Запускати ці URL",

        ["Dialog.TagsPlaceholder"] = "tag1, tag2, tag3",
        ["Dialog.AddToCategory"] = "Додати до категорії",

        ["Import.Title"] = "Імпорт",
        ["Export.Title"] = "Експорт",
        ["SmartTerminal.Title"] = "Smart Terminal",
        ["Snippet.Direct"] = "Пряме посилання",
        ["Snippet.Group"] = "Група посилань",

        ["App.StartupFailed"] = "Не вдалося запустити застосунок.{0}{0}{1}",
        ["App.ChromeMissing"] = "Google Chrome не знайдено на цьому комп'ютері.\n\nУстановіть Google Chrome і запустіть застосунок ще раз.\nПосилання: https://www.google.com/chrome/",
        ["App.SingleInstanceFailed"] = "Не вдалося ініціалізувати режим одного екземпляра.{0}{0}{1}",
        ["App.HotkeyUnavailable"] = "Не вдалося зареєструвати глобальну гарячу клавішу {0}.\nМожливо, її вже використовує інший застосунок.",
        ["App.CredentialUnavailable"] = "Windows Credential Manager недоступний.\n\nAPI-токен буде перевипускатися після кожного перезапуску, що зламає наявні інтеграції n8n.\n\nПереконайтеся, що застосунок не запущено як системну службу.",
        ["App.HttpStartFailed"] = "Не вдалося запустити HTTP-інтеграцію n8n на порту {0}.\nПеревірте, чи не зайнятий цей порт іншим застосунком.\nТокен зберігається у Windows Credential Manager: {1}",
        ["App.ApplicationError"] = "Помилка застосунку",

        ["Tray.Open"] = "Відкрити",
        ["Tray.Hide"] = "Сховати",
        ["Tray.About"] = "Про програму",
        ["Tray.Close"] = "Закрити",
        ["MainWindow.TrayUnavailable"] = "Іконка в системному треї недоступна.\n\nПеревірені шляхи до іконки:\n{0}\n{1}\n\nЗастосунок продовжить роботу без інтеграції з треєм.",
    };

    public static string Get(string key)
    {
        var dictionary = ResolveDictionary();
        if (dictionary.TryGetValue(key, out var value))
        {
            return value;
        }

        return English.TryGetValue(key, out var fallback) ? fallback : key;
    }

    public static string Format(string key, params object?[] args)
    {
        return string.Format(CultureInfo.CurrentCulture, Get(key), args);
    }

    private static IReadOnlyDictionary<string, string> ResolveDictionary()
    {
        return ResolveLanguageCode() switch
        {
            "ru-RU" => Russian,
            "uk-UA" => Ukrainian,
            _ => English,
        };
    }

    private static string ResolveLanguageCode()
    {
        var configured = AppConfig.NormalizeUiLanguage(AppConfig.UiLanguage);
        if (!string.Equals(configured, AppConfig.UiLanguageSystem, StringComparison.Ordinal))
        {
            return configured;
        }

        var current = CultureInfo.CurrentUICulture;
        if (string.Equals(current.TwoLetterISOLanguageName, "ru", StringComparison.OrdinalIgnoreCase))
        {
            return AppConfig.UiLanguageRussian;
        }

        if (string.Equals(current.TwoLetterISOLanguageName, "uk", StringComparison.OrdinalIgnoreCase))
        {
            return AppConfig.UiLanguageUkrainian;
        }

        return "en-US";
    }
}
