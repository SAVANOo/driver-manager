using DriverManager.Core.Persistence;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Seleção de fontes de catálogo compartilhada entre CLI e Desktop, evitando que
/// cada host decida (e divirja) sobre quais provedores consultar.
/// </summary>
/// <param name="OnlineWua">The online wua value.</param>
/// <param name="IncludeCatalog">The include catalog value.</param>
/// <param name="IncludeGames">The include games value.</param>
public sealed record ScanSourceOptions(
    bool OnlineWua = false,
    bool IncludeCatalog = false,
    bool IncludeGames = true);
