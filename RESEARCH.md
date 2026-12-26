# Research: Delphi → XmlKit

Дата исследования: 2026-12-26.

## Изученный функциональный эталон

| Файл | Строк | Роль |
|---|---:|---|
| csXSDLib.pas | 5765 | модель XSD, подключение библиотек, разрешение типов и ref, путь |
| csXSDLibTools.pas | 714 | валидация, ошибки, кэш, вставка XML-узла |
| csXSDLibViewer_FRM.pas | 884 | дерево, RTTI, выбор узла, переход по пути |
| csXSDLibOrgViewer_FRM.pas | 254 | блок-схема, аннотация, инспектор |
| csXSDLibViewer_FRM.dfm | 587 | форма просмотрщика |
| csXSDLibOrgViewer_FRM.dfm | 135 | форма диаграммы |

### Сопоставление

- TXSDLibrary.LoadXSD / ApplyTypedObjects → XmlSchemaSet.Add / Compile.
- TXSDElement.InternalAssignTyped (строка 2408) копирует разрешенный тип в
  элемент. В XmlKit это представление контекста через ElementSchemaType,
  контекстное дерево и AttributeUses / ContentTypeParticle.
- GetTypeByName/GetRefByName → таблицы QName стандартной SOM.
- GetXSDElementByXPath (строка 1692) → поиск контекстной проекции; не копировать
  старые fallback-правила поиска (риск возвращения неправильного элемента).
- TXSDRestriction.GetTextValue (строка 4482) → enum facets + annotation;
  прикладной декодер справочников еще не реализован.
- TXSDViewerFrm.tlXSDLibExpanding → ленивые SchemaNode и TreeViewItem.
- TXSDViewerFrm.SelectXSDElement → в перспективе SchemaElementPicker.
- TLibOrgViewerFrm → SchemaDiagramView (упрощенный ограниченный граф).
- TcsXSDValidator → XmlReaderSettings.ValidationType=Schema и Diagnostic.
- csXMLAddNode/GetXmlPosition → будущий XmlKit.Documents, порядок вставки
  нельзя корректно определить только по плоскому списку дочерних имен.
- TcsXSDLibCache → будущий кеш схем с версионированием dependencies/fingerprint.

Вывод: стандартная SOM покрывает загрузку/компиляцию, но прикладная навигация,
справочники, структурирование данных и редактирование требуют надстроек.

## Компоненты

| Кандидат | Лицензия / оценка | Решение |
|---|---|---|
| Avalonia 11.3.24 | MIT; совместимость подтверждается сборкой .NET 10 | Используем базовые TreeView, TabControl, GridSplitter |
| AvaloniaEdit 11.3.0 | MIT, .NET 6+/netstandard2.0; сборка и headless тест с Avalonia 11.3.24 успешны | Используем для исходников и XML-подсветки |
| Avalonia.PropertyGrid | MIT по репозиторию; подходящий универсальный инспектор, но зависимость и AOT требуют отдельной апробации | Явные дескрипторы на первом этапе |
| TreeDataGrid | Новейшие редакции имеют иной режим лицензирования; версия и условия требуют выбора владельцем | Пока обычный TreeView, чтобы не зависеть от платных контролов |
| Dock.Avalonia | MIT; мощная стыковка окон | Отложить, GridSplitter достаточен для MVP |
| MSAGL | MIT, готовая раскладка графов; готовые viewers не Avalonia | Отложить, свой ограниченный Canvas |
| xUnit + Avalonia.Headless.XUnit | Тестовые зависимости | Используем для проверки ядра и контролов |

Не подключенные компоненты не собирались в этом окружении: совместимость
и Native AOT не подтверждены. Выбранные компоненты проверяются тестами,
но Native AOT также не заявлен.

При первоначальном restore Avalonia 11.3.8 получено NU1903 для
Tmds.DBus.Protocol 0.21.2 (GHSA-xrw6-gwf8-vvr9). Переход на 11.3.24 разрешил
0.21.3; предупреждение больше не возникает. Это не гарантия отсутствия иных
уязвимостей — продолжаем NuGet audit при restore.

## Две реализации UI

В alpha.1 компоновка создавалась в C#. В alpha.2 вся постоянная разметка
и шаблоны перенесены в AXAML; состояние и операции — в ViewModel. В отличие
от генерации UI-кода это дает прямое редактирование разметки и статическую
проверку compiled bindings. Динамические контейнеры дерева и диаграмма
сохранены в C# ради ленивой материализации и вычисляемой раскладки.
Состав зависимостей и SOM-ядро одинаковы. Поддержку Native AOT это само по себе
не доказывает.

## Источники

- https://learn.microsoft.com/en-us/dotnet/standard/data/xml/traversing-xml-schemas
- https://learn.microsoft.com/en-us/dotnet/api/system.xml.schema.xmlschemaset
- https://www.nuget.org/packages/Avalonia.Desktop/11.3.24
- https://www.nuget.org/packages/Avalonia.AvaloniaEdit/11.3.0
- https://github.com/AvaloniaUI/AvaloniaEdit
- https://github.com/bodong1987/Avalonia.PropertyGrid
- https://github.com/wieslawsoltes/Dock
- https://github.com/microsoft/automatic-graph-layout
- https://docs.avaloniaui.net/docs/deployment/native-aot
- https://v11.docs.avaloniaui.net/docs/concepts/headless/headless-xunit/
- https://github.com/advisories/GHSA-xrw6-gwf8-vvr9
