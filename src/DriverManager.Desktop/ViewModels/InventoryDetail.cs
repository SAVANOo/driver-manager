using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DriverManager.Core.Catalog;
using DriverManager.Core.Composition;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Elevation;
using DriverManager.Core.Export;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Presentation;
using DriverManager.Core.Privacy;
using DriverManager.Core.Retention;
using DriverManager.Core.Security;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.Accessibility;
using DriverManager.Desktop.Elevation;
using DriverManager.Desktop.Themes;

namespace DriverManager.Desktop.ViewModels;

public sealed record InventoryDetail(
    string Name,
    string Manufacturer,
    string Version,
    string Date,
    string Inf,
    string HardwareIds);
