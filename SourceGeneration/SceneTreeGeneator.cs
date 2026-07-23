using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.CSharp;

namespace GDSceneTree.SourceGeneration;

[Generator]
public class SceneTreeGenerator : IIncrementalGenerator
{
  const string DefaultNodeRefsVar = "Refs";
  const string DefaultDictionaryName = "Dictionary";
  const string FullAttrScenePathsMapAttribute = "GDSceneTree.ScenePathsMapAttribute";
  const string FullAttrSceneNodeTreeAttribute = "GDSceneTree.SceneNodeTreeAttribute";

  static ISymbol? GetNamedTypeSymbolByPathFromCompilation(string path, Compilation compilation)
  {
    var fileNameWoExt = Path.GetFileNameWithoutExtension(path);

    var tree = compilation.SyntaxTrees.FirstOrDefault(t => t.FilePath == path);

    if (tree is null)
      return null;

    var root = tree.GetRoot();
    var classDecl = root
      .DescendantNodes()
      .OfType<TypeDeclarationSyntax>()
      .FirstOrDefault(decl => decl.Identifier.Text == fileNameWoExt);

    if (classDecl is null)
      return null;

    return compilation.GetSemanticModel(tree).GetDeclaredSymbol(classDecl);
  }

  static string GetTypeKeyword(ITypeSymbol typeSymbol)
  => typeSymbol.TypeKind switch
  {
    TypeKind.Class when typeSymbol.IsRecord => "record",
    TypeKind.Class => "class",
    TypeKind.Struct when typeSymbol.IsRecord => "record struct",
    TypeKind.Struct => "struct",
    _ => typeSymbol.TypeKind.ToString()
  };

  static string[] GetContainingTypes(ISymbol symbol)
  {
    var c = symbol.ContainingType;
    var result = new List<string>();
    while (c != null)
    {
      result.Add($"{GetTypeKeyword(c)} {c.Name}");
      c = c.ContainingType;
    }
    return [.. result];
  }

  static bool TryGetAttributeCtorArg<T>(ITypeSymbol symbol, string attrFullName, int index, [MaybeNullWhen(false)] out T result)
  {
    result = default!;
    var attr = symbol.GetAttributes().FirstOrDefault(at => at.AttributeClass?.ToDisplayString() == attrFullName);
    if (attr == null)
      return false;
    var args = attr.ConstructorArguments;
    if (index < 0 || index >= args.Length)
      return false;
    if (args[index].Value is T val)
    {
      result = val;
      return true;
    }
    return false;
  }

  class TscnModel(
    string path,
    Toml toml
  ) : IEquatable<TscnModel>
  {
    public string Path = path;
    public Toml Toml = toml;

    public bool Equals(TscnModel? other)
      => other != null && other.Path == Path;

    public override bool Equals(object? obj) => Equals(obj as TscnModel);

    public override int GetHashCode()
      => Path.GetHashCode();
  }

  record TempModel(
    string FullName,
    INamedTypeSymbol Symbol,
    AttributeData? Attr,
    ClassDeclarationSyntax Syntax
  );

  record ConfigModel(
    string? ProjDir,
    string? NodeRefsVar
  );

  record NodeModel(
    string Type,
    string Name,
    string Path
  );

  class Model(
    string BaseTypeFullName,
    string Namespace,
    string Name,
    string FullName,
    string Keyword,
    ImmutableEquatableArray<string> ContainingTypes,
    ImmutableEquatableArray<NodeModel> NodeModels,
    TscnModel Tscn
  ) : IEquatable<Model>
  {
    public readonly string BaseTypeFullName = BaseTypeFullName;
    public string Namespace = Namespace;
    public string Name = Name;
    public string FullName = FullName;
    public string Keyword = Keyword;
    public ImmutableEquatableArray<string> ContainingTypes = ContainingTypes;
    public ImmutableEquatableArray<NodeModel> NodeModels = NodeModels;
    public TscnModel Tscn = Tscn;

    public bool Equals(Model? other)
      => other != null && other.FullName == FullName;

    public override bool Equals(object? obj)
      => Equals(obj as Model);

    public override int GetHashCode()
      => FullName.GetHashCode();
  }

  record MapModel(
    string Namespace,
    string Name,
    string Keyword,
    string BaseDir,
    string DictName
  );

  record Spec(
    string ProjDir,
    string NodeRefsVar,
    ImmutableEquatableArray<Model> Models,
    ImmutableEquatableArray<MapModel> MapModels,
    ImmutableEquatableArray<Diagnostic> Diags
  );

  static int FindIndex<T>(ReadOnlySpan<T> span, Func<T, bool> predicate)
  {
    for (var i = 0; i < span.Length; i++)
    {
      if (predicate(span[i]))
        return i;
    }
    return -1;
  }

  static string PathToCurrentPlatform(string path)
    => path.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

  static string PathToPosix(string path)
    => path.Replace('\\', '/');

  static bool TryGetTscnNodeScriptFullTypeName(
    string projDir,
    Compilation compilation,
    Toml.Node node,
    Toml.Node[] allNodes,
    [MaybeNullWhen(false)] out string result
  )
  {
    if (
      node.Props.TryGetValue("script", out var spt) &&
      spt.TryAsFunction(out var sptFn) &&
      sptFn.Name == "ExtResource" &&
      allNodes.FirstOrDefault(n =>
        n.Name == "ext_resource" &&
        n.Attrs.GetValueOrDefault("type") == "Script" &&
        n.Attrs.GetValueOrDefault("id") == sptFn.Parameters.FirstOrDefault()
      ) is { } targetSpt &&
      targetSpt.Attrs.TryGetValue("path", out var sptUriPath) &&
      PathToCurrentPlatform(Path.Join(projDir, sptUriPath.StringValue.Replace("res://", ""))) is string sptCSPath &&
      GetNamedTypeSymbolByPathFromCompilation(sptCSPath, compilation) is { } sptCSSymbol
    )
    {
      result = sptCSSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
      return true;
    }
    result = null;
    return false;
  }

  public void Initialize(IncrementalGeneratorInitializationContext context)
  {
    var configProvider = context.AnalyzerConfigOptionsProvider
      .Select((optionsProvider, _) =>
      {
        optionsProvider.GlobalOptions.TryGetValue("build_property.ProjectDir", out var projectDir);
        optionsProvider.GlobalOptions.TryGetValue("build_property.GDSceneTreeNodeRefsVar", out var nodeRefsVar);
        return new ConfigModel(projectDir, nodeRefsVar);
      });

    var mapModelProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
      FullAttrScenePathsMapAttribute,
      predicate: static (node, _) => node is ClassDeclarationSyntax,
      transform: static (ctx, _) =>
      {
        var syntax = (ClassDeclarationSyntax)ctx.TargetNode;
        if (ctx.TargetSymbol is not INamedTypeSymbol namedSymbol)
          return null;
        var baseDir = "";
        var dictName = DefaultDictionaryName;
        if (TryGetAttributeCtorArg<string>(namedSymbol, FullAttrScenePathsMapAttribute, 0, out var baseDirOr))
          baseDir = baseDirOr;
        if (TryGetAttributeCtorArg<string>(namedSymbol, FullAttrScenePathsMapAttribute, 1, out var dictNameOr))
          dictName = dictNameOr;
        return new MapModel(
          Namespace: namedSymbol.ContainingNamespace.ToDisplayString(),
          Name: namedSymbol.Name,
          Keyword: syntax.Keyword.Text,
          BaseDir: baseDir,
          DictName: dictName
        );
      }
    );

    var tempNodesProvider = context.SyntaxProvider.ForAttributeWithMetadataName(
      FullAttrSceneNodeTreeAttribute,
      predicate: static (node, _) => node is ClassDeclarationSyntax typeDecl &&
                                    !typeDecl.Modifiers.Any(SyntaxKind.StaticKeyword),
      transform: static (ctx, _) =>
      {
        var syntax = (ClassDeclarationSyntax)ctx.TargetNode;
        if (ctx.SemanticModel.GetDeclaredSymbol(syntax, _) is not INamedTypeSymbol sym)
          return null;
        return new TempModel(
          FullName: sym.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
          Symbol: sym,
          Attr: ctx.Attributes.FirstOrDefault(att => att.AttributeClass?.ToDisplayString() == FullAttrSceneNodeTreeAttribute),
          Syntax: syntax
        );
      }
    );

    var specsProvider = configProvider
      .Combine(context.CompilationProvider)
      .Combine(context.AdditionalTextsProvider.Collect())
      .Combine(tempNodesProvider.Collect())
      .Combine(mapModelProvider.Collect())
      .Select((pair, _) =>
    {
      var models = new List<Model>();

      var diags = new List<Diagnostic>();

      var ((((cfg, compilation), filesImmArr), tempModelImmArr), mapImmArr) = pair;

      var projDir = cfg.ProjDir ?? "";
      var nodeRefsVar = cfg.NodeRefsVar ?? DefaultNodeRefsVar;

      var tscnDict = new Dictionary<string, TscnModel>();

      foreach (var file in filesImmArr)
      {
        if (file.GetText(_) is not { Lines.Count: > 0 } tscnTexts)
          continue;
        var relPath = PathToPosix(Path.GetRelativePath(projDir, file.Path));
        try
        {
          var toml = Toml.ParseAll([.. tscnTexts.Lines.Select(l => l.ToString())]);
          tscnDict[relPath] = new TscnModel(
            path: relPath,
            toml: toml
          );
        }
        catch (Exception e)
        {
          diags.Add(Diagnostic.Create(
            DiagnosticDescriptors.TscnParseFailed,
            Location.Create(relPath, default, default),
            e.Message
          ));
        }
      }

      var tempModels = tempModelImmArr.OfType<TempModel>().ToArray();

      if (tscnDict.Count <= 0 && tempModels.Length > 0)
      {
        diags.Add(Diagnostic.Create(DiagnosticDescriptors.TscnNoAnyFileNotFound, Location.None));
      }

      foreach (var tempModel in tempModels)
      {
        var (fullName, sym, attr, syx) = tempModel;
        if (attr == null)
          continue;

        var loc = sym.Locations.FirstOrDefault();

        var fp = syx.SyntaxTree.FilePath;

        var specifiedPath = (attr.ConstructorArguments.FirstOrDefault().Value as string) ?? "";
        var isSpecifiedPath = !string.IsNullOrEmpty(specifiedPath);

        if (isSpecifiedPath && specifiedPath.Contains('\\'))
        {
          diags.Add(Diagnostic.Create(DiagnosticDescriptors.TscnSpecifiedBackslashNotAllowed, loc, specifiedPath));
          continue;
        }

        var tscnRelPath = isSpecifiedPath
          ? specifiedPath
          : PathToPosix(Path.GetRelativePath(projDir, Path.Join(Path.GetDirectoryName(fp), $"{Path.GetFileNameWithoutExtension(fp)}.tscn")));
        if (!tscnDict.TryGetValue(tscnRelPath, out var tscnModel))
        {
          diags.Add(isSpecifiedPath
            ? Diagnostic.Create(DiagnosticDescriptors.TscnSpecifiedNotFound, loc, tscnRelPath)
            : Diagnostic.Create(DiagnosticDescriptors.TscnNotFound, loc, tscnRelPath));
          continue;
        }

        var nodeModels = new Dictionary<string, NodeModel>();

        var nodes = tscnModel.Toml.Nodes.Where(v => v.Name == "node").ToArray();

        foreach (var node in nodes)
        {
          if (
            !node.Attrs.TryGetValue("name", out var nodeName) ||
            !node.Attrs.TryGetValue("parent", out var parent)
          )
            continue;

          var nodeType = "";

          Diagnostic? diag = null;

          if (node.Attrs.TryGetValue("type", out var nt))
          {
            if (TryGetTscnNodeScriptFullTypeName(projDir, compilation, node, tscnModel.Toml.Nodes, out var nodeTypeFromScript))
              nodeType = nodeTypeFromScript;
            else
              nodeType = nt.StringValue;
          }
          else if (
            node.Attrs.TryGetValue("instance", out var attrIns) &&
            attrIns.TryAsFunction(out var insFn) &&
            insFn.Name == "ExtResource" &&
            tscnModel.Toml.Nodes.FirstOrDefault(n =>
              n.Name == "ext_resource" &&
              n.Attrs.GetValueOrDefault("type") == "PackedScene" &&
              n.Attrs.GetValueOrDefault("id") == insFn.Parameters.FirstOrDefault()
            ) is { } extNode &&
            extNode.Attrs.TryGetValue("path", out var extPath) &&
            tscnDict.TryGetValue(extPath.StringValue.Replace("res://", ""), out var extTscn) &&
            extTscn.Toml.Nodes.FirstOrDefault(n => n.Name == "node" && !n.Attrs.ContainsKey("parent")) is { } extRoot
          )
          {
            if (TryGetTscnNodeScriptFullTypeName(projDir, compilation, extRoot, extTscn.Toml.Nodes, out var nodeTypeFromScript))
              nodeType = nodeTypeFromScript;
            else if (extRoot.Attrs.TryGetValue("type", out var rootType))
              nodeType = rootType.StringValue;
            else
              diag = Diagnostic.Create(DiagnosticDescriptors.TscnUnknownPackedSceneNodeType, loc, nodeName);
          }

          if (diag != null)
          {
            diags.Add(diag);
          }

          if (!string.IsNullOrEmpty(nodeType))
          {
            nodeModels[nodeName] = new NodeModel(
              nodeType,
              nodeName,
              parent != "." ? $"{parent}/{nodeName}" : nodeName);
          }
        }

        var baseFullName = sym.BaseType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? "";

        models.Add(new(
          BaseTypeFullName: tempModels.Any(m => m.FullName == baseFullName) ? baseFullName : "",
          Namespace: sym.ContainingNamespace.ToDisplayString(),
          Name: sym.Name,
          FullName: fullName,
          ContainingTypes: GetContainingTypes(sym).ToImmutableEquatableArray(),
          Keyword: syx.Keyword.Text,
          NodeModels: nodeModels.Values.ToImmutableEquatableArray(),
          Tscn: tscnModel
        ));
      }
      return new Spec(
        ProjDir: projDir,
        NodeRefsVar: nodeRefsVar,
        Models: models.ToImmutableEquatableArray(),
        MapModels: mapImmArr.OfType<MapModel>().ToImmutableEquatableArray(),
        Diags: diags.ToImmutableEquatableArray()
      );
    });


    context.RegisterSourceOutput(
      specsProvider,
      (spc, spec) =>
    {
      var (projDir, nodeRefsVar, models, mapModels, diags) = spec;

      foreach (var diag in diags)
        spc.ReportDiagnostic(diag);

      projDir ??= "";

      foreach (var mapModel in mapModels)
      {
        var baseDir = mapModel.BaseDir;

        var sb = new StringBuilder()
          .AppendLine($"namespace {mapModel.Namespace};");

        sb.AppendLine($"partial {mapModel.Keyword} {mapModel.Name} {{");
        {
          foreach (var model in models)
          {
            if (!model.Tscn.Path.StartsWith(baseDir))
              continue;
            sb.AppendLine($"  public static readonly global::GDSceneTree.PathData<{model.FullName}> {Path.GetFileNameWithoutExtension(model.Tscn.Path)} = new(\"res://{model.Tscn.Path}\");");
          }
        }


        var dictName = mapModel.DictName;
        if (string.IsNullOrEmpty(dictName))
          dictName = DefaultDictionaryName;

        sb.AppendLine($"  public static readonly global::System.Collections.Generic.IReadOnlyDictionary<global::System.Type, string> {dictName} = new global::System.Collections.Generic.Dictionary<global::System.Type, string>() {{");

        foreach (var model in models)
        {
          if (!model.Tscn.Path.StartsWith(baseDir))
            continue;
          sb.AppendLine($"  {{ typeof({model.FullName}), \"res://{model.Tscn.Path}\" }}, ");
        }

        sb.AppendLine($"  }};");

        sb.AppendLine($"}}");

        spc.AddSource($"{mapModel.Namespace}.{mapModel.Name}.ScenePathsMap.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));
      }

      foreach (var model in models)
      {
        var tomlNodes = model.Tscn.Toml.Nodes;

        var sb = new StringBuilder()
          .AppendLine("using System;")
          .AppendLine("using System.Collections.Generic;")
          .AppendLine("using Godot;");

        if (!string.IsNullOrEmpty(model.Namespace))
          sb.AppendLine($"namespace {model.Namespace};");

        foreach (var t in model.ContainingTypes)
          sb.Append("partial ").Append(t).Append(" { ");

        sb.AppendLine()
          .AppendLine($"partial {model.Keyword} {model.Name}")
          .AppendLine($"{{");
        {
          var baseTypeFullName = model.BaseTypeFullName;
          var isNew = !string.IsNullOrEmpty(model.BaseTypeFullName);
          var newStr = isNew ? "new" : "";

          sb.AppendLine($"  public readonly static {newStr} global::GDSceneTree.PathData<{model.Name}> ResourcePath = new(\"res://{model.Tscn.Path}\");");

          sb.AppendLine($"  public {newStr} class NodePaths")
            .AppendLine($"  {{");
          foreach (var node in model.NodeModels)
            sb.AppendLine($"    public const string {node.Name} = \"{node.Path}\";");
          sb.AppendLine($"  }}");

          sb.AppendLine($"  public {newStr} class NodeReferences {(isNew ? " : " + baseTypeFullName + ".NodeReferences" : "")}")
            .AppendLine($"  {{");
          if (isNew)
            sb.AppendLine($"    public NodeReferences({baseTypeFullName} node) : base(node) {{ }}");
          else
            sb.AppendLine($"    protected readonly {model.Name} @TNode;")
              .AppendLine($"    public NodeReferences({model.Name} node) => @TNode = node;");

          foreach (var node in model.NodeModels)
          {
            sb.AppendLine($"    private {node.Type} _{node.Name};")
              .AppendLine($"    public {node.Type} {node.Name} => _{node.Name} ??= @TNode.GetNode<{node.Type}>(NodePaths.{node.Name});");
          }
          sb.AppendLine($"  }}");

          sb.AppendLine($"  private NodeReferences __{nodeRefsVar};");
          sb.AppendLine($"  public {newStr} NodeReferences {nodeRefsVar} => __{nodeRefsVar} ??= new(this);");
        }
        sb.AppendLine($"}}");

        foreach (var _ in model.ContainingTypes)
          sb.Append("} ");


        spc.AddSource($"{model.Namespace}.{model.Name}.SceneNodeTree.g.cs", SourceText.From(sb.ToString(), Encoding.UTF8));

      }
    });

  }
}