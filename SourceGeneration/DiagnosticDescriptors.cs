using Microsoft.CodeAnalysis;

namespace GDSceneTree.SourceGeneration;

internal static class DiagnosticDescriptors
{
  public static DiagnosticDescriptor TscnNoAnyFileNotFound { get; } = new(
    id: "GDST1001",
    title: "No any tscn file found",
    messageFormat: "No any .tscn file found, It's possible that the .tscn file wasn't included in the .csproj file using the <AdditionalFiles> tag",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);
  public static DiagnosticDescriptor TscnSpecifiedNotFound { get; } = new(
    id: "GDST1002",
    title: "Specified tscn not found",
    messageFormat: "Specified tscn file path not found or empty: {0}",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);
  public static DiagnosticDescriptor TscnNotFound { get; } = new(
    id: "GDST1003",
    title: "Tscn not found",
    messageFormat: "Tscn file not found or empty: {0}",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);
  public static DiagnosticDescriptor TscnParseFailed { get; } = new(
    id: "GDST1004",
    title: "Tscn parse failed",
    messageFormat: "Failed to parse tscn file: {0}, Reason: {1}",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);

  public static DiagnosticDescriptor TscnUnknownNodeType { get; } = new(
    id: "GDST1005",
    title: "Tscn unknown node type",
    messageFormat: "Tscn unknown node type of: {0}",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);
  public static DiagnosticDescriptor TscnUnknownPackedSceneNodeType { get; } = new(
    id: "GDST1006",
    title: "Tscn unknown PackedScene node type",
    messageFormat: "Tscn unknown PackedScene node type of: {0}",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);


  public static DiagnosticDescriptor TscnSpecifiedBackslashNotAllowed { get; } = new(
    id: "GDST1010",
    title: "Specified tscn file path backslash not allowed",
    messageFormat: "Backslash are not allowed in the specified tscn file path: {0}",
    category: "GDSceneTree.Generator",
    defaultSeverity: DiagnosticSeverity.Warning,
    isEnabledByDefault: true);


}