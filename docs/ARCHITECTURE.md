# Architecture — 0.1.0-alpha.1

```mermaid
flowchart TD
    ST[XmlKit.Studio] --> CT[XmlKit.Controls]
    CT --> SC[XmlKit.Schema]
    SC --> CO[XmlKit.Core]
    SC --> SYS[System.Xml.Schema]
    CT --> AV[Avalonia / AvaloniaEdit]
```

## Loading and security

`SchemaLoader.LoadAsync` выполняет синхронные XML-операции на worker thread.
`LocalSchemaResolver` проверяет разрешенный локальный корень, исключает
reparse points/символические ссылки, UNC и сетевые URI. Снимки файлов ограничены
32 MiB на файл / 128 MiB суммарно / 512 файлов по умолчанию. Все полученные
файлы проверяются безопасным XmlReader с DTD Prohibit, XmlResolver=null.
Общий лимит символов XSD — 64 Mi символов для одного чтения. Схема компилируется
XmlSchemaSet; сетевой резолвер не используется. Ошибки разрешения зависимостей
собираются как Error, даже если XmlSchemaSet сообщает лишь Warning.

Вторая загрузка из тех же байтов через XmlSchema.Read формирует raw SOM,
независимую от компиляции; malformed source остается доступен как текст.
Поддерживаются XML-декларации с legacy encodings, включая windows-1251.
Файловый снимок предотвращает рассогласование двух чтений. Проверка
пути и reparse points не является операционной песочницей против конкурентной
подмены файлов — не давать недоверенному процессу права записи в каталог.
Отмена чтения кооперативна: сам вызов XmlSchemaSet.Compile() нельзя прервать
внутри библиотечного метода, отмена учитывается при выходе из него.

## Navigation

`SchemaDocument` содержит набор скомпилированных схем, raw SOM, исходники,
диагностику. Считается read-only после загрузки; объекты SOM технически изменяемы,
поэтому потребитель не должен их мутировать.

`SchemaTree` проецирует ссылки на стандартные XmlSchemaObject, создает узлы
по запросу, не клонирует типы. Raw mode использует исходные XmlSchema.Items и
Includes; Compiled mode использует GlobalElements, GlobalTypes, GlobalAttributes
и таблицы групп; Expanded mode использует ElementSchemaType, ContentTypeParticle,
AttributeUses. Коллекции sequence/all/choice не сплющиваются; кратность указывается
для конкретной частицы, а не для всего результирующего пути.

Рекурсивный тип определяется только по предкам конкретной ветви, не глобальным
visited set: один тип может быть легально использован в разных ветвях.
Путь локальных имен предназначен для просмотра и простого поиска, а не идентичности
объекта; QName показывается отдельно. При нескольких совпадениях UI сообщает
об неоднозначности. Рекурсивные ветви ограничены маркером, поиск ограничен
50 000 узлов и глубиной 128.

`SchemaInspector` предоставляет явные read-only дескрипторы для основных SOM
классов. Это не полный RTTI PropertyGrid: не все публичные свойства представлены.
Не добавляет reflection и пригоден для дальнейшего исследования AOT.

## UI

Code-first Avalonia UI, документное состояние в SchemaDocumentViewModel,
переиспользуемые SchemaTreeView, SchemaPropertyInspector, SchemaDiagramView,
SchemaDocumentView. Studio отвечает за вкладки и системные диалоги.
При встраивании DocumentView в другой Avalonia-хост подключить FluentTheme
и ресурс `avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml`.

Блочная диаграмма использует Canvas и простую иерархическую раскладку.
Она отображает ближайших потомков выбранного узла, не заменяет настоящий граф
XSD, не делает cross-link/портовую раскладку. Отрисовка строится при открытии
вкладки Diagram. Ограничены глубина и количество блоков; выбор блока обновляет
инспектор, но пока не прокручивает дерево к блоку.

## Validation

XmlReaderSettings.ValidationType=Schema, набор скомпилированных схем,
ReportValidationWarnings и ProcessIdentityConstraints; сетевые schemaLocation
и inline schema не загружаются. Валидация потоковая, но identity constraints
могут требовать состояние, пропорциональное числу ключей. Диагностика хранится
в памяти; для объемных ошибок планируется лимит/стриминг.

## Boundaries

- System.Xml.Schema поддерживает XSD 1.0. XSD 1.1 требует другой реализации.
- Пока нет точной карты всех применений именованных типов, поиска по QName,
  перехода к объявлению и вычисления эффективной обязательности.
- Не проверено на реальных пакетах Росреестра.
- Studio пока не редактор XSD/XML. Изменяемая модель, генерация XML и mapping —
  будущие отдельные модули.
- Native AOT/trimming не включены до отдельной апробации System.Xml.Schema,
  AvaloniaEdit и ресурсов тем. Обычная self-contained публикация — первый этап.
