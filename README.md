# XmlKit

Универсальный SDK для XML и XSD на .NET 10 / C# 14. Первый модуль — работа
со схемами XML Schema 1.0 через стандартный `System.Xml.Schema`. XmlKit Studio
демонстрирует SDK и дает самостоятельный инструмент исследования XSD.

**Статус:** 0.1.0-alpha.2, вариант AXAML + MVVM. API пока нестабильный.

## Две реализации интерфейса

- **main / 0.1.0-alpha.1** — исходная code-first версия (коммит `4bbd4b1`).
- **axaml / 0.1.0-alpha.2** — те же возможности SDK, декларативная разметка
  Avalonia в `.axaml` и скомпилированные привязки к ViewModel.

Ядро Core, Schema и все их тесты не изменены. Разметка окон/контролов
в `src/XmlKit.Studio/Views`, `src/XmlKit.Studio/App.axaml` и
`src/XmlKit.Controls/*.axaml`. Динамическая раскладка диаграммы и ленивая
материализация узлов дерева остаются в C#; операции и состояние представлены
ViewModel. Никаких дополнительных NuGet-пакетов MVVM.

При использовании патча на существующем репозитории сначала создайте отдельную
ветку `axaml` от main. Ваши пакеты XSD и настройки IDE не затрагиваются.

## Запуск

Вариант для Windows x64: распаковать portable-архив целиком и запустить
`XmlKit.Studio.exe`. Установка .NET отдельно для self-contained сборки не нужна.
Сначала нажать Open sample, затем Open XSD… и выбрать свою корневую схему.

Сборка из исходников (PowerShell):

```powershell
dotnet --version
dotnet restore XmlKit.slnx -m:1
dotnet build XmlKit.slnx -c Debug -m:1
dotnet test XmlKit.slnx -c Debug -m:1
dotnet build XmlKit.slnx -c Release -m:1
dotnet test XmlKit.slnx -c Release -m:1
dotnet run --project src/XmlKit.Studio
```

Запуск с конкретной схемой:

```powershell
dotnet run --project src/XmlKit.Studio -- samples/demo.xsd
```

Portable Windows:

```powershell
dotnet publish src/XmlKit.Studio -c Release -r win-x64 --self-contained true -m:1 -o artifacts/win-x64
```

Нужен .NET SDK 10.0.100 или более свежий feature band 10.0.x (`global.json`).
Для Windows 10/11 x64 предназначена self-contained сборка; она не является Native AOT.

## Что умеет Studio

- Открытие нескольких корневых XSD во вкладках, повторная загрузка, закрытие.
- Отмена длительной операции (кооперативная).
- Список реально загруженных XSD-файлов, включая include/import.
- Три режима просмотра: Raw schema, Compiled schema, Expanded tree.
- Ленивое раскрытие узлов; скомпилированные типы и атрибуты, sequence/choice/all,
  ограничения, перечисления, группы, аннотации, рекурсивные ссылки.
- Read-only Object Inspector: свойства SOM, типы, кратность, источник, путь.
- Навигация по пути из локальных имен (например, `/record/metadata/author`).
  Это не полноценный XPath и не namespace-aware селектор.
- Просмотр исходника с номерами строк и XML-подсветкой (AvaloniaEdit).
- Документация, диагностика компиляции и переход к XSD по ошибке.
- Вкладка Diagram: интерактивные блоки выбранной ветви (до 80 блоков и глубины 8).
- Проверка XML по активному скомпилированному набору схем.

Ctrl+O — открыть XSD; Ctrl+W — закрыть вкладку. Для валидации образца откройте
`samples/demo.xsd`, затем Validate XML… и `valid.xml` или `invalid.xml`.

## SDK

```csharp
using XmlKit.Schema;

var document = await new SchemaLoader().LoadAsync("samples/demo.xsd");

foreach (var diagnostic in document.Diagnostics)
    Console.WriteLine(diagnostic);

if (document.IsCompiled)
{
    foreach (var root in SchemaTree.Create(document, SchemaView.Expanded))
        Console.WriteLine(root.Label);

    var match = SchemaPathSearch.Find(
        SchemaTree.Create(document, SchemaView.Expanded), "/record/code");

    if (match.Matches.Count == 1)
        foreach (var p in SchemaInspector.Describe(match.Matches[0].Last()))
            Console.WriteLine($"{p.Name} = {p.Value}");
}
```

Для схем с импортами из соседних папок API поддерживает явное задание безопасного
корневого каталога: `new SchemaLoadOptions(AllowedDirectory: packageDirectory)`.
В Studio по умолчанию разрешены только каталог корневого XSD и его подкаталоги.
Ссылки на сетевые ресурсы, UNC, выход из разрешенного каталога и reparse points
запрещены. Не отключать эту защиту для ненадежных документов.

## Репозиторий

- `src/XmlKit.Core` — диагностические контракты.
- `src/XmlKit.Schema` — независимое от UI ядро.
- `src/XmlKit.Controls` — переиспользуемые Avalonia-компоненты.
- `src/XmlKit.Studio` — приложение.
- `tests/XmlKit.Schema.Tests` — тесты ядра.
- `tests/XmlKit.Controls.Tests` — headless-тесты реальных контролов Avalonia.
- `samples` — искусственные тестовые схемы (не документы Росреестра).
- `docs/ARCHITECTURE.md` — архитектура и ограничения.
- `RESEARCH.md` — сопоставление с Delphi и выбор зависимостей.
- `TODO.md` — дорожная карта.

Код Delphi, предоставленный как функциональный эталон, не является частью
репозитория и не включен в архивы. При необходимости его можно локально
поместить в игнорируемый каталог `reference/delphi`.

Лицензию самого XmlKit должен выбрать владелец репозитория; сторонние библиотеки
используются под их собственными лицензиями.
