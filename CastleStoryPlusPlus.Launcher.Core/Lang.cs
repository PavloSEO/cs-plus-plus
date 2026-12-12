using System.Globalization;

namespace CastleStoryPlusPlus.Launcher.Core;

// The language of the window. Texts are written in English in the code: T finds the English template in the table
// below and, when Russian is on, uses its Russian one (same {0} placeholders). Anything not in the table stays English.
public static class Lang
{
	// Set once at the start (DefaultRussian) and again when the player switches the language.
	public static bool Russian { get; set; }

	// The saved choice ("ru" or "en"); with none, the language of Windows.
	public static bool DefaultRussian(string? saved)
	{
		if (saved == "ru")
		{
			return true;
		}
		if (saved == "en")
		{
			return false;
		}
		return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
	}

	public static string T(string en, params object[] args)
	{
		string template = Russian && Templates.TryGetValue(en, out string? ru) ? ru : en;
		return args.Length > 0 ? string.Format(CultureInfo.InvariantCulture, template, args) : template;
	}

	// Key: the English template as written in the code. (The file is UTF-8.)
	private static readonly Dictionary<string, string> Templates = new Dictionary<string, string>
	{
		["GitHub refused the request (too many requests from this address); try again in a few minutes"] = "GitHub отклонил запрос (слишком много запросов с этого адреса); попробуйте через несколько минут",
		["only https downloads are made: {0}"] = "скачивание возможно только по https: {0}",
		["Open a GitHub issue"] = "Открыть issue на GitHub",
		["Packing..."] = "Упаковка...",
		["Saved as {0}. Drop it onto the GitHub issue that opened in the browser."] = "Сохранено: {0}. Перетащите файл в issue на GitHub, который открылся в браузере.",
		["Checking the game files"] = "Проверка файлов игры",
		["Downloading {0}"] = "Скачивание {0}",
		["Unpacking"] = "Распаковка",
		["unexpected release layout: no {0} in the package"] = "неожиданное устройство релиза: в пакете нет {0}",
		["the package has no {0}"] = "в пакете нет {0}",
		["Comparing with the installed version"] = "Сравнение с установленной версией",
		["Waiting for the game to close"] = "Ждём, пока закроется игра",
		["Installing {0}"] = "Установка {0}",
		["Done"] = "Готово",
		["Installed {0}; the converted game content was kept."] = "Установлено: {0}; преобразованный контент игры сохранён.",
		["Installed {0}; the first start converts the game again (about a minute)."] = "Установлено: {0}; при первом запуске игра преобразуется заново (около минуты).",
		["Cancelled; nothing was changed."] = "Отменено; ничего не изменилось.",
		["the downloaded launcher does not match SHA256SUMS; not updating it"] = "скачанный лаунчер не совпадает с SHA256SUMS; обновление отменено",
		["Steam has changed Castle Story, so {0} does not fit it yet ({1} files differ). Waiting for a compatible addon release; nothing was changed, the addon you have keeps working with the game it was made for."] = "Steam изменил Castle Story, поэтому {0} пока не подходит к ней (отличается файлов: {1}). Ждём совместимый релиз аддона; ничего не изменено, установленный аддон работает с той версией игры, для которой он сделан.",
		["SHA256SUMS of {0} has no line for {1}; not installing"] = "В SHA256SUMS релиза {0} нет строки для {1}; установка отменена",
		["the download of {0} does not match SHA256SUMS ({1} instead of {2}); not installing"] = "скачанный {0} не совпадает с SHA256SUMS ({1} вместо {2}); установка отменена",
		["the addon is still running; close it and try again"] = "аддон ещё запущен; закройте его и повторите",
		["GitHub only"] = "Только GitHub",
		["Auto"] = "Авто",
		["Downloads come from the project's server only. Files are checked against GitHub's SHA256SUMS; if GitHub cannot be reached, against the server's copy of it."] = "Файлы скачиваются только с сервера проекта. Проверка идёт по SHA256SUMS с GitHub; если GitHub недоступен, то по копии на сервере.",
		["Downloads come from GitHub only. Can be slow with some providers."] = "Файлы скачиваются только с GitHub. У некоторых провайдеров это медленно.",
		["Downloads come from the project's server, and from GitHub when the server fails. Files are always checked against GitHub's SHA256SUMS."] = "Файлы скачиваются с сервера проекта, а при его сбое с GitHub. Проверка всегда идёт по SHA256SUMS с GitHub.",
		["no answer in {0} s"] = "нет ответа за {0} с",
		[" KB"] = " КБ",
		[" MB"] = " МБ",
		["{0} s"] = "{0} с",
		["{0} min {1} s"] = "{0} мин {1} с",
		["{0} of {1}"] = "{0} из {1}",
		["{0}/s"] = "{0}/с",
		["{0} left"] = "осталось {0}",
		["{0} (pre-release)"] = "{0} (пре-релиз)",
		["(no release notes)"] = "(описания релиза нет)",
		["Defaults set; Save settings writes them."] = "Значения по умолчанию выставлены; «Сохранить настройки» запишет их.",
		["Save settings"] = "Сохранить настройки",
		["Defaults"] = "По умолчанию",
		["on"] = "вкл",
		["Install the addon first."] = "Сначала установите аддон.",
		["Read from {0}. Close the game before saving: it keeps its own copy while it runs."] = "Прочитано из {0}. Закройте игру перед сохранением: пока она запущена, у неё своя копия.",
		["The game writes this file on its first start with the addon; saving makes it now."] = "Игра создаёт этот файл при первом запуске с аддоном; сохранение создаст его сейчас.",
		["The game is running: close it first, or it writes its own values over these."] = "Игра запущена: сначала закройте её, иначе она перезапишет эти значения своими.",
		["Saved. They apply the next time the game starts."] = "Сохранено. Применится при следующем запуске игры.",
		["Could not save: {0}"] = "Не удалось сохранить: {0}",
		["Record a voice note"] = "Записать голосом",
		["Attach the logs (launcher.log, LogOutput.log; they show folder names on this PC)"] = "Приложить логи (launcher.log, LogOutput.log; в них видны названия папок на этом ПК)",
		["Close"] = "Закрыть",
		["Report a problem"] = "Сообщить о проблеме",
		["What happened? What did you do just before?"] = "Что случилось? Что вы делали перед этим?",
		["Stop recording"] = "Остановить запись",
		["Record again"] = "Записать заново",
		["Voice note: {0} s"] = "Голосовая заметка: {0} с",
		["No voice note was saved."] = "Голосовая заметка не сохранилась.",
		["Recording... {0} s (at most {1} min)"] = "Запись... {0} с (максимум {1} мин)",
		["Write a few words or record a voice note first."] = "Сначала напишите пару слов или запишите голосовую заметку.",
		["Keeps Castle Story++ installed and up to date. Steam's Play still starts the original game."] = "Устанавливает и обновляет Castle Story++. Кнопка «Играть» в Steam по-прежнему запускает оригинальную игру.",
		["Change"] = "Сменить",
		["Open"] = "Открыть",
		["What's new"] = "Что нового",
		["Settings"] = "Настройки",
		["PLAY"] = "ИГРАТЬ",
		["Check for updates"] = "Проверить обновления",
		["Uninstall"] = "Удалить",
		["Include pre-releases"] = "Включать пре-релизы",
		["not found (choose it with Change)"] = "не найдена (выберите кнопкой «Сменить»)",
		["The launcher was updated to v{0}."] = "Лаунчер обновлён до v{0}.",
		["not installed"] = "не установлен",
		["Checking for updates..."] = "Проверка обновлений...",
		["Could not check for updates ({0}). The installed addon still works."] = "Не удалось проверить обновления ({0}). Установленный аддон работает.",
		["{0}  (compatible)"] = "{0}  (совместима)",
		["{0}  (changed by Steam)"] = "{0}  (изменена Steam)",
		["Castle Story was not found in your Steam libraries. Choose its folder with Change (in Steam: Castle Story > Manage > Browse local files)."] = "Castle Story не найдена в библиотеках Steam. Выберите её папку кнопкой «Сменить» (в Steam: Castle Story > Управление > Просмотреть локальные файлы).",
		["Steam's Castle Story is not the version {0} is made for. Waiting for a compatible addon release; nothing is broken, the addon you have keeps its settings and files."] = "Castle Story в Steam не той версии, для которой сделан {0}. Ждём совместимый релиз аддона; ничего не сломано, установленный аддон сохраняет настройки и файлы.",
		["Steam's Castle Story is not the version {0} is made for. Waiting for a compatible addon release; nothing is broken, nothing was installed."] = "Castle Story в Steam не той версии, для которой сделан {0}. Ждём совместимый релиз аддона; ничего не сломано, ничего не установлено.",
		["The addon is not installed. Install {0} into {1}."] = "Аддон не установлен. Установить {0} в {1}.",
		["An update is ready: {0} (you have {1})."] = "Есть обновление: {0} (у вас {1}).",
		["An update is ready: {0} (you have {1}). It fits the game Steam has now."] = "Есть обновление: {0} (у вас {1}). Оно подходит к текущей версии игры в Steam.",
		["Steam has updated Castle Story, so the installed addon {0} does not match it. Waiting for a compatible addon release; nothing is broken. Check again later."] = "Steam обновил Castle Story, и установленный аддон {0} ей больше не подходит. Ждём совместимый релиз аддона; ничего не сломано. Проверьте позже.",
		["There is no addon release to install yet."] = "Релизов аддона для установки пока нет.",
		["You have the newest release, {0}."] = "У вас последний релиз, {0}.",
		["Up to date, {0}."] = "Всё актуально, {0}.",
		["The release notes need a connection to GitHub."] = "Для описания релизов нужно соединение с GitHub.",
		["Installed {0}"] = "Установлено: {0}",
		["Rolled back to {0}"] = "Откат до {0}",
		["Updated to {0}"] = "Обновлено до {0}",
		["Release notes of {0}"] = "Описание релиза {0}",
		["No release has a package yet."] = "Ни у одного релиза пока нет пакета.",
		["What's new since {0} ({1} releases)"] = "Что нового с {0} (релизов: {1})",
		["What's new since {0}"] = "Что нового с {0}",
		["Release notes of {0} (older than yours)"] = "Описание релиза {0} (старее вашего)",
		["could not check"] = "не удалось проверить",
		["no release has a package yet"] = "ни у одного релиза пока нет пакета",
		["newest"] = "новейший",
		["installed"] = "установлен",
		["Try again"] = "Повторить",
		["Install {0}"] = "Установить {0}",
		["Update to {0}"] = "Обновить до {0}",
		["Roll back to {0}"] = "Откатить до {0}",
		["Updating the launcher"] = "Обновление лаунчера",
		["Updating the launcher to {0}"] = "Обновление лаунчера до {0}",
		["The launcher was updated; restarting."] = "Лаунчер обновлён; перезапуск.",
		["Roll back from {0} to {1}?\n\nThe addon's settings and the converted game content are kept. To go forward again, pick a newer release in the list."] = "Откатить с {0} до {1}?\n\nНастройки аддона и преобразованный контент игры сохранятся. Чтобы вернуться вперёд, выберите более новый релиз в списке.",
		["Cancel"] = "Отмена",
		["Waiting for the game to close..."] = "Ждём, пока закроется игра...",
		["The update did not go through: {0}. The installed version was kept."] = "Обновление не удалось: {0}. Установленная версия сохранена.",
		["The addon is already running."] = "Аддон уже запущен.",
		["Starting Castle Story with {0}..."] = "Запуск Castle Story с {0}...",
		["Choose the Castle Story folder (the one with Castle Story.exe and Castle Story_Data). In Steam: Castle Story > Manage > Browse local files."] = "Выберите папку Castle Story (где лежат Castle Story.exe и Castle Story_Data). В Steam: Castle Story > Управление > Просмотреть локальные файлы.",
		["That is not a Castle Story folder: it has no Castle Story.exe and Castle Story_Data."] = "Это не папка Castle Story: в ней нет Castle Story.exe и Castle Story_Data.",
		["Remove {0}?\n\nThis deletes the addon folder ({1}), its shortcuts and this launcher. Castle Story itself, your saves and Steam's Play are not touched. The addon's settings go with the folder."] = "Удалить {0}?\n\nБудут удалены папка аддона ({1}), его ярлыки и этот лаунчер. Сама Castle Story, ваши сохранения и кнопка «Играть» в Steam не затрагиваются. Настройки аддона удалятся вместе с папкой.",
		["Waiting for the addon to close..."] = "Ждём, пока закроется аддон...",
		["Could not remove everything: {0}"] = "Не удалось удалить всё: {0}",
		["{0} was removed. The game, your saves and Steam's Play were not touched."] = "{0} удалён. Игра, ваши сохранения и кнопка «Играть» в Steam не затронуты.",
		["{0} is already open."] = "{0} уже открыт.",
		["Installed"] = "Установлено",
		["Release"] = "Релиз",
		["Castle Story"] = "Castle Story",
		["Addon folder"] = "Папка аддона",
		["Addon log"] = "Лог аддона",
		["Launcher log"] = "Лог лаунчера",
		["Energy per firefly"] = "Энергия за светлячка",
		["Rain"] = "Дождь",
		["Days between rains"] = "Дней между дождями",
		["Giant size"] = "Размер великана",
		["Horde strength"] = "Сила орды",
		["Strength per extra player"] = "Сила за каждого доп. игрока",
		["Bricktrons per player"] = "Бриктронов на игрока",
		["Autosave every (min)"] = "Автосохранение каждые (мин)",
		["Energy per brewed firefly, relative to the blue crystal it costs."] = "Энергия за сваренного светлячка относительно стоимости синего кристалла.",
		["Now and then it rains (the host decides). Applies after a restart of the game."] = "Время от времени идёт дождь (решает хост). Применяется после перезапуска игры.",
		["Game days between rains on average; 0: no rain by itself."] = "В среднем игровых дней между дождями; 0: дождя самого по себе нет.",
		["Drawn size of a giant bricktron."] = "Отображаемый размер бриктрона-великана.",
		["Corruptron health, damage and wave size relative to the game's own."] = "Здоровье и урон корраптронов и размер волны относительно значений игры.",
		["Enemies get this much stronger for every player beyond the first."] = "Враги становятся сильнее на это значение за каждого игрока после первого.",
		["Before research (the game's own cap is 15)."] = "До исследований (штатный лимит игры: 15).",
		["Minutes of play between autosaves; 0: off."] = "Минут игры между автосохранениями; 0: выключено.",
	};
}
