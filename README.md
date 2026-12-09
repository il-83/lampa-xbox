# Lampa Xbox — личная UWP-обёртка

Неофициальная UWP-обёртка для [Lampa](https://github.com/yumata/lampa-source) на Xbox Series X|S.
Рассчитана на **личное использование через Dev Mode**, а не на публикацию в Microsoft Store.

## Почему отдельный репозиторий

Обёртка — это отдельное приложение: UWP-проект, XAML, нативный ввод, манифест пакета.
Если положить её в форк Lampa, она будет мешать обновлениям из upstream и смешивать
две разные кодовые базы. Поэтому форк `lampa-uwp` остаётся чистым, а обёртка живёт здесь
и забирает собранные ассеты из форка скриптом.

## Что внутри

```
src/LampaXbox/
  App.xaml / App.xaml.cs        — запуск, fullscreen
  MainPage.xaml / .cs           — WebView2, загрузка local/remote, ошибки
  AppConfig.cs                  — URL, User-Agent, флаги
  Input/WebViewBridge.cs        — синтетические keydown/keyup для Lampa
  Input/GamepadRouter.cs        — опрос Xbox-геймпада и маппинг
  Web/lampa/                    — сюда скрипт кладёт build/github/lampa
scripts/prepare-lampa.ps1|sh    — сборка ассетов из форка
```

Ключевые решения:

- **WebView2**, а не старый EdgeHTML WebView. На Xbox WebView2 поддерживается с ноября 2023,
  хотя часть документации Microsoft до сих пор пишет обратное.
- Локальные ассеты отдаются через `https://lampa.local` (`SetVirtualHostNameToFolderMapping`),
  поэтому работают относительные пути, воркеры и service worker. Если папка пустая —
  приложение открывает `https://lampa.mx/`.
- **User-Agent подменяется на Android TV.** Lampa видит `Windows NT` как десктопный браузер,
  включает мышиную навигацию и ломает управление с геймпада. С UA `Android TV`
  `Platform.tvbox()` возвращает `true`, а `navigation_type` остаётся `controll`.
- Геймпад опрашивается через `Windows.Gaming.Input.Gamepad`, а не через KeyDown WebView2:
  так ввод не зависит от того, какой элемент сейчас в фокусе.
- Ввод отправляется в существующий обработчик Lampa (`src/core/keypad.js`) синтетическими
  `keydown`/`keyup` с подставленными `keyCode`/`which`. Стрелки Lampa обрабатывает на
  `keydown`, Enter — на `keyup`, поэтому важно отправлять и то, и другое.

## Требования

- Windows 11 + Visual Studio 2022 с workload **Universal Windows Platform development**
  и Windows 11 SDK **10.0.22621**.
- Node.js 18/20 LTS — только для сборки ассетов Lampa.
- Xbox Series X|S с активированным **Dev Mode** (приложение Dev Mode Activation в Store,
  разовая активация). В Dev Home видны IP консоли и PIN для пары.
- Форк Lampa рядом: `~/dev/lampa-uwp` (или укажите путь параметром).

## Быстрый старт

1. Собрать веб-часть Lampa и положить её в проект:

   ```powershell
   pwsh .\scripts\prepare-lampa.ps1 -LampaRepo ..\lampa-uwp
   ```

   или на Linux/macOS (только подготовка ассетов):

   ```bash
   ./scripts/prepare-lampa.sh ../lampa-uwp
   ```

   Скрипт выполняет `npm install`, `npx gulp pack_github` и копирует
   `build/github/lampa` в `src/LampaXbox/Web/lampa`.

2. Открыть `LampaXbox.sln` в Visual Studio 2022.
3. Выбрать конфигурацию **Debug | x64**.
4. В свойствах проекта → **Debug** указать:
   - Target device: **Remote Machine**
   - Remote machine: IP из Dev Home на Xbox
   - Authentication Mode: **Universal (Unencrypted Protocol)**
5. Нажать **F5** / **Deploy**. При первом подключении VS попросит PIN из Dev Home.
6. Приложение появится в Dev Home на консоли.

Для Release-сборки с `.NET Native` первый билд может идти долго; для отладки начните с Debug.

Если Visual Studio просит сертификат: откройте `Package.appxmanifest` → **Packaging** →
**Choose Certificate** → **Create test certificate**. Для Dev Mode этого достаточно.

Более подробные заметки по WebView2, UA и отладке: `docs/xbox-notes.md`.
Чек-лист скрытой публикации в Store: `docs/store-checklist.md`.

## Управление

| Кнопка | Действие |
|---|---|
| D-pad / левый стик | навигация по интерфейсу |
| A | выбор / Enter; удержание — long press |
| B | назад |
| X | контекстное меню (long press) |
| Y | поиск Lampa |
| View (две квадратика) | настройки Lampa |
| Menu (гамбургер) | главное меню Lampa |
| LB / RB | перемотка назад / вперёд в плеере, с автоповтором |
| Нажатие левого стика | long press |

Клавиатура и мышь продолжают работать через WebView2: геймпадный роутер их не перехватывает.

## Настройки

`src/LampaXbox/AppConfig.cs`:

- `PreferLocalAssets` — использовать `Web/lampa`, если он собран.
- `RemoteUrl` — запасной адрес (по умолчанию `https://lampa.mx/`).
- `UserAgent` — TV-UA для правильного определения платформы. Не добавляйте `Windows NT`.
- `AllowInsecureContent` — разрешить `http://`-запросы со страницы `https://lampa.local`
  (нужно для TorrServer в локальной сети). Включать осознанно, требует перезапуска.
- `ShowDebugOverlay` — диагностический оверлей на несколько секунд после старта
  (в Debug включён).

## Ограничения и заметки

- Это **не Store-сборка**: нет сертификации, age rating, Store listing и т.п.
  Для розничного Home нужно публиковать пакет в Store (и решать вопросы прав на Lampa).
- Локальные ассеты отдаются по HTTPS, поэтому `http://TorrServer` может блокироваться
  как mixed content. Варианты: `AllowInsecureContent = true`, TorrServer с HTTPS,
  или загрузка с удалённого HTTPS-адреса.
- Фоновое аудио и System Media Transport Controls пока не реализованы — при сворачивании
  приложения воспроизведение в WebView2 не гарантируется.
- Если на Xbox чёрный экран: проверьте обновление системы (WebView2 на Xbox появился
  в конце 2023), пересоберите ассеты и проверьте, что `Web/lampa/index.html` попал в пакет.
- Для отладки WebView2 на Xbox используется remote debugging через `edge://inspect`
  и `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--enable-features=msEdgeDevToolsWdpRemoteDebugging`.

## Лицензии

Код обёртки — MIT (см. `LICENSE`). Lampa распространяется под GPL-2.0; собранные ассеты
в `Web/lampa` генерируются из вашего форка и в репозиторий не коммитятся. При
распространении сборки соблюдайте GPL-2.0 и права на контент/товарные знаки.
