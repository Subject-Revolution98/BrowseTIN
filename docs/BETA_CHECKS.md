# Проверка 0.3.2beta2

В облачной Linux-среде исходники объединены, выполнены лексическая проверка изменённых C#-файлов, проверка уникальности и структуры переводов, разбор XML и YAML и 7 488 вариантов расчёта геометрии. Это не компиляция C# и не реальный запуск WinForms.

## Windows (отдельная папка, не основной профиль)
1. Распакуйте архив исходников и откройте PowerShell в папке BrowseTIN.
2. Выполните `./build.ps1 -Test -IdleTest -EngineTest`. Скрипт использует Windows .NET Framework и проверяет подпись Microsoft WebView2 SDK. Если SDK отсутствует, потребуется доступ к официальному NuGet.
3. Убедитесь, что тесты завершились успешно. Готовый EXE и обе DLL находятся в `bin/BrowseTIN/`. Не копируйте только EXE.
4. В отдельном тестовом профиле проверьте 20 пустых вкладок (движок не должен запускаться), HTTPS-сайт, таймер, полный месяц при украинском языке, выбор и сохранение 20 виджетов, заметки, цвета, импорт тестовых закладок и установку проверенного распакованного расширения.
5. Проверяйте прокси только с известным доверенным сервером. Не вводите личные данные в публичный отчёт GitHub. Не считайте строгую блокировку трекеров или DNS-over-HTTPS равнозначной VPN.

## Публичная beta-ветка

Сборку можно получить из артефакта успешного запуска GitHub Actions на ветке beta. Релиз и тег не создаются автоматически.

### Memory revision 2
- Optional lightweight YouTube watch pages skip image thumbnails, including animated thumbnails, not media, scripts or seek previews. Other sites and the YouTube homepage remain unchanged. Reload after changing the option.
- Shift+Esc offers manual JS heap collection, with measured heap before and after; this is not overall RAM. Real YouTube playback/memory needs manual A/B testing at identical quality and elapsed time.
