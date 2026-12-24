# Changelog

## 1.1.0

### Added

- .NET 11.0 target.
- `System.Text.Json` values (`JsonElement`, `JsonNode`) are compared by content.
- `MaxDifferences(n)` stops a comparison early, and `DiffResult.IsTruncated` tells whether a limit cut it short.
- `UseComparer<T>` accepts an `IValueComparer<T>`.
- Optional ANSI colors: `ToConsole(useColors: true)`.
- `[DiffDisplayName]`, `[DiffOrder]` and `[DiffKey]` can be applied to fields.

### Security

- System.Text.Json is updated to 11.0.1 in the .NET Standard build. Version 10.0.15 is affected by
  GHSA-jhxf-6qff-p2jg and GHSA-mr7c-36pq-2g89.
- The CSV exporter escapes spreadsheet formulas, the Markdown exporter escapes markup, and the text exporters
  escape control characters.

### Fixed: differences that were missed

- Public fields, which includes every value tuple.
- An object referenced from several places was compared only once, even against different objects.
- `Int128`, `Half`, `BigInteger`, and other types that expose little or none of their value through properties.
- Non-generic collections such as `ArrayList`, arrays of different dimensions, and repeated `[DiffKey]` values.

### Fixed: other

- A cyclic graph compared with `IgnoreCollectionOrder()` no longer ends the process with a stack overflow.
- Relative URIs, properties hidden with `new`, and dictionaries such as `ExpandoObject` no longer throw.
- The XML exporter no longer fails on control characters, and declares UTF-8 instead of UTF-16.
- Exported values no longer depend on the current culture, and dates keep their full precision.
- `ComparedPropertyCount` no longer counts simple properties twice.
- `UseCulture()` had no effect, and `UseComparer<T>()` had none for nullable types or unordered collections.

### Changed behavior to be aware of when upgrading

- `IgnoreNullValues()` and `IgnoreDefaultValues()` had no effect before. They now ignore a property that is null, or
  has its default value, on either side.
- `IgnoreProperty<T>(x => x.Name)` only applies to `T` and derived types. It used to ignore `Name` on every type.
- An item removed from a `[DiffKey]` collection is reported under its key, such as `["PROD-A"]`, as added and modified
  items already were. It used to be reported under its index, such as `[0]`.
- Sets are compared without regard to order.
- `DateOnly`, `TimeOnly` and similar types are reported as one difference instead of one per component.
- An `ObjectDiffer` no longer changes when the builder that created it is modified.
