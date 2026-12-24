# SmartObjectDiffKit

[![NuGet Version](https://img.shields.io/nuget/v/SmartObjectDiffKit.svg)](https://www.nuget.org/packages/SmartObjectDiffKit)
[![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**SmartObjectDiffKit** is a lightweight, high-performance, and enterprise-grade object comparison library for .NET. It allows you to compare any two object graphs (e.g. models, POCOs, collections, Dictionaries) and produce detailed, highly-configurable, human-readable, and machine-readable difference reports.

Optimized for low allocation and high throughput, it is ideal for audit logging, version history tracking, change detection, and automated integration testing.

---

## Key Features

- 🔍 **Deep Comparison**: Traverses nested object graphs, collections, dictionaries, and `System.Text.Json` documents.
- 🏷️ **Custom Display Names**: Customize property paths using `[DiffDisplayName("Custom Name")]`.
- 🔑 **Key-Based Collections**: Align elements in collections automatically by key property using `[DiffKey]`.
- ⚡ **High Performance**: Caches typed member accessors and type metadata, and compares simple values without boxing them.
- 🔀 **Order-Insensitive Matching**: Match collection elements structurally or by key, disregarding their index position.
- 📝 **Multiple Exporters**: Generate output in **JSON**, **XML**, **Markdown**, **HTML**, **CSV**, **Plain Text**, and **Console** (optionally colored) formats.
- 🛡️ **Lightweight & Dependency-Minimal**: Core library multi-targets **.NET Standard 2.0**, **.NET 10.0**, and **.NET 11.0** (zero external dependencies on .NET 10 and later).
- 🔄 **Circular Reference Detection**: Handles cycles and shared references, and compares each pair of objects only once.

---

## Installation

Install via NuGet Package Manager CLI:

```bash
dotnet add package SmartObjectDiffKit
```

---

## Quick Start

Compare two simple objects using the default configuration:

```csharp
using SmartObjectDiffKit;

var oldUser = new { Name = "John Doe", Age = 30 };
var newUser = new { Name = "Jane Doe", Age = 31 };

// Compare objects and get result
DiffResult result = ObjectDiffer.Create().Compare(oldUser, newUser);

Console.WriteLine(result.IsEqual);          // False
Console.WriteLine(result.DifferenceCount);   // 2

foreach (var diff in result.Differences)
{
    Console.WriteLine($"[{diff.DifferenceType}] {diff.PropertyPath}: '{diff.OldValue}' -> '{diff.NewValue}'");
}
// Output:
// [Modified] Age: '30' -> '31'
// [Modified] Name: 'John Doe' -> 'Jane Doe'
```

Public properties and public fields are compared, in alphabetical order unless `[DiffOrder]` says otherwise.

---

## Advanced Configurations

### 1. Key-Based Collection Comparison (`[DiffKey]`)

By default, lists are compared by index (ordered comparison). If you add, remove, or shuffle elements, this can lead to many incorrect modifications being reported. 

By decorating an identity property with `[DiffKey]`, the comparison engine automatically matches corresponding elements between the collections by their key:

```csharp
public class OrderItem
{
    [DiffKey]
    public string ProductId { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

var oldItems = new List<OrderItem>
{
    new() { ProductId = "PROD-A", Quantity = 5 },
    new() { ProductId = "PROD-B", Quantity = 2 }
};

var newItems = new List<OrderItem>
{
    // The items are swapped in position, and PROD-A quantity changed
    new() { ProductId = "PROD-B", Quantity = 2 },
    new() { ProductId = "PROD-A", Quantity = 8 }
};

var result = ObjectDiffer.Create().Compare(oldItems, newItems);

// It correctly matches PROD-A and reports the modified quantity, instead of mismatching elements!
// PropertyPath will reflect the key: ["PROD-A"].Quantity
var diff = result.Differences[0];
Console.WriteLine($"{diff.PropertyPath}: {diff.OldValue} -> {diff.NewValue}"); 
// Output: ["PROD-A"].Quantity: 5 -> 8
```

Added and removed items are reported under their key as well, such as `["PROD-C"]`. Only items without a key are reported under their index.

### 2. Custom Property Names (`[DiffDisplayName]`)

Use `[DiffDisplayName]` to change how properties are displayed in output reports (great for generating customer-facing audit logs):

```csharp
public class Employee
{
    [DiffDisplayName("Job Title")]
    public string Role { get; set; } = string.Empty;

    [DiffDisplayName("Monthly Salary")]
    public decimal Salary { get; set; }
}

var result = ObjectDiffer.Create().Compare(emp1, emp2);
// If Salary changes, the PropertyPath in the report will be "Monthly Salary" instead of "Salary".
```

### 3. Display Sorting (`[DiffOrder]`)

Control the order in which properties are evaluated and displayed in output files:

```csharp
public class Product
{
    [DiffOrder(1)]
    public string Name { get; set; } = string.Empty;

    [DiffOrder(2)]
    public decimal Price { get; set; }
}
```

### 4. Ignoring Properties

You can ignore properties in multiple ways:

```csharp
// 1. By decorating the property in code
public class Account
{
    [DiffIgnore]
    public string InternalToken { get; set; } = string.Empty;
}

// 2. By property name in configuration builder
var differ = ObjectDiffer.Create()
    .IgnoreProperty("LastModifiedDate")
    .Build();

// 3. By strong-typed lambda expression (only affects Account and types derived from it)
var differ = ObjectDiffer.Create()
    .IgnoreProperty<Account>(x => x.InternalToken)
    .Build();

// 4. By generic predicate (e.g. ignore all properties starting with "Temp")
var differ = ObjectDiffer.Create()
    .IgnoreProperty((name, type) => name.StartsWith("Temp"))
    .Build();
```

### 5. Ignoring Collection Order globally

If elements do not have a defined `[DiffKey]`, you can still check for equality without regarding order by enabling `IgnoreCollectionOrder()`:

```csharp
var oldList = new List<int> { 1, 2, 3 };
var newList = new List<int> { 3, 1, 2 };

var result = ObjectDiffer.Create()
    .IgnoreCollectionOrder()
    .Compare(oldList, newList);

Console.WriteLine(result.IsEqual); // True
```
*Note: If complex objects do not have a `[DiffKey]`, the engine will fall back to deep structural verification to match them.*

Sets, such as `HashSet<T>`, are always compared without regard to order.

### 6. Custom Comparers

Replace the built-in comparison for a type by implementing `IValueComparer<T>`:

```csharp
using SmartObjectDiffKit.Comparers;

public class ToleranceComparer : IValueComparer<double>
{
    public bool AreEqual(double x, double y) => Math.Abs(x - y) < 0.001;
}

var differ = ObjectDiffer.Create()
    .UseComparer<double>(new ToleranceComparer())
    .Build();
```

### 7. Other Options

| Option | Effect |
|---|---|
| `TrimStrings()`, `NormalizeWhitespace()`, `NormalizeLineEndings()` | Normalize strings before comparing them |
| `CaseInsensitive()` | Ignore case in string values and `[DiffKey]` values |
| `UseCulture(culture)` | Compare strings by the rules of a culture |
| `IgnoreNullValues()` | Ignore a property that is `null` on either side |
| `IgnoreDefaultValues()` | Ignore a property that has its type's default value on either side |
| `IgnoreReadOnlyProperties()` | Ignore properties without a setter |
| `MaxDepth(n)` | Do not compare values nested more than `n` levels deep (default 32) |
| `MaxDifferences(n)` | Stop after `n` differences (default unlimited) |
| `WithDefaultSeverity(severity)` | Set the severity given to differences (type changes are always `High`) |

When `MaxDepth` or `MaxDifferences` cuts a comparison short, `result.IsTruncated` is `true`. Check it before relying on `result.IsEqual`.

### 8. What Is Not Compared

- Private members, and the extra properties of a type that is itself a collection. Such types are compared by their elements.
- Objects of different runtime types. They are reported as one `TypeChanged` difference.

---

## Exporting Reports

SmartObjectDiffKit provides rich extensions to serialize your diff reports into various formats.

```csharp
var result = ObjectDiffer.Create().Compare(oldObj, newObj);

string json     = result.ToJson(indented: true); // System.Text.Json format
string xml      = result.ToXml();                // Standard XML format
string markdown = result.ToMarkdown();           // Beautiful Markdown table report
string html     = result.ToHtml();               // Styled responsive HTML report
string csv      = result.ToCsv();                // Comma-separated values
string text     = result.ToPlainText();          // Clean tabular raw text
string console  = result.ToConsole(useColors: true); // Console lines, colored with ANSI escape sequences
```

Values are formatted the same way whatever the current culture is, and dates keep their full precision. Each exporter also escapes values so that they cannot alter the report: markup in HTML and Markdown, control characters in text output, and spreadsheet formulas in CSV. A program that needs the unmodified CSV values can use `new CsvDiffExporter(escapeFormulas: false)` from `SmartObjectDiffKit.Exporters`.

### Example Markdown Output

```markdown
# Diff Report

**Status:** Different
**Differences:** 1
**Elapsed Time:** 2.45ms
**Objects Compared:** 5

## Differences

| Property Path | Type | Old Value | New Value | Severity |
|---|---|---|---|---|
| `Address.City` | Modified | Springfield | Shelbyville | Medium |
```

---

## Thread Safety & Caching

The library is completely thread-safe and optimized for production environments:
- **Immutable Configuration**: `ObjectDiffer` instances are immutable once constructed. You can register them as Singletons in dependency injection containers.
- **Cached Metadata**: Inspects each type once and reads its members through typed delegates instead of reflection.
- **Isolated Contexts**: Each comparison call spawns a private state container (`ComparisonContext`) ensuring thread isolation.

---

## Target Frameworks

- **SmartObjectDiffKit** (Core Library): `.NET Standard 2.0`, `.NET 10.0` & `.NET 11.0` (Runs on .NET Core, .NET 5 and later, and .NET Framework 4.6.2+).
- **Tests**: `.NET 10.0`, `.NET 11.0`, and `.NET Framework 4.8` (Windows only).

Building the repository requires the .NET 11 SDK.

---

## License

This project is licensed under the **MIT License**.