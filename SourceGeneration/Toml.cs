using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GDSceneTree.SourceGeneration;

public class Toml
{

  public class Node
  {
    public readonly string Name;
    public readonly Dictionary<string, Value> Attrs;
    public readonly Dictionary<string, Value> Props;

    public override string ToString()
    {
      var sb = new StringBuilder();
      sb.AppendLine($"[{Name} {string.Join(' ', Attrs.Select(kv => kv.Key + '=' + kv.Value.ToString()))}]");
      foreach (var (k, v) in Props)
      {
        sb.AppendLine($"{k} = {v}");
      }
      return sb.ToString();
    }

    public Node(
      string name,
      Dictionary<string, Value> attrs,
      Dictionary<string, Value> props
    )
    {
      Name = name;
      Attrs = attrs.ToDictionary(kv => kv.Key, kv => kv.Value);
      Props = props.ToDictionary(kv => kv.Key, kv => kv.Value);
    }
  }

  public struct FunctionValue
  {
    public readonly string Raw;
    public readonly string Name;
    public readonly Value[] Parameters;
    public static readonly FunctionValue Default = new("", "", []);
    public override string ToString() => Raw;

    public static bool TryParse(string str, out FunctionValue value)
    {
      value = Default;
      if (string.IsNullOrEmpty(str))
        return false;
      if (
        !(char.IsLetter(str[0]) || str[0] == '_') ||
        str[^1] != ')'
      )
        return false;
      var nameEndIndex = -1;
      var paramList = new List<Value>();
      var input = str.AsSpan();
      while (input.Length > 0)
      {
        if (nameEndIndex < 0)
        {
          nameEndIndex = input.IndexOf('(');
          if (nameEndIndex < 0)
            return false;
          input = input[(nameEndIndex + 1)..];
          continue;
        }
        var ch = input[0];
        if (ch == '"')
        {
          input = input[1..];
          var quoteRightIndex = input.IndexOf('"');
          if (quoteRightIndex < 0)
            return false;
          paramList.Add(new(input[..quoteRightIndex].ToString()));
          input = input[(quoteRightIndex + 1)..];
          continue;
        }
        if (ch == ',' || ch == ' ')
        {
          input = input[1..];
          continue;
        }
        var nextComma = input.IndexOf(',');
        var orEnd = nextComma >= 0 ? nextComma : input.Length - 1;
        var nextParam = input[..orEnd];
        if (nextParam.Length > 0)
          paramList.Add(new(nextParam.ToString()));
        input = input[(orEnd + 1)..];
      }
      if (nameEndIndex < 0)
        return false;
      value = new(str, str[..nameEndIndex], [.. paramList]);
      return true;
    }

    public FunctionValue(string raw, string name, Value[] parameters)
    {
      Raw = raw;
      Name = name;
      Parameters = parameters;
    }
  }

  public readonly struct Value : IEquatable<Value>
  {
    public static readonly Value Empty = new("");
    public static bool IsNullOrEmpty(Value obj) => string.IsNullOrEmpty(obj.StringValue) || obj.StringValue == "null";
    public readonly string StringValue;

    public static implicit operator string(Value obj) => obj.ToString();
    public Value(string str) => StringValue = str;
    public override string ToString() => StringValue;

    public int AsInt()
    {
      if (!int.TryParse(StringValue, out var parsed)) return 0;
      return parsed;
    }

    public float AsFloat()
    {
      if (!float.TryParse(StringValue, out var parsed)) return 0;
      return parsed;
    }

    public bool TryAsFunction(out FunctionValue fn)
    {
      if (FunctionValue.TryParse(StringValue, out var parsed))
      {
        fn = parsed;
        return true;
      }
      fn = FunctionValue.Default;
      return false;
    }

    public bool Equals(Value other)
      => StringValue == other.StringValue;
    public override bool Equals(object? obj)
      => obj is Value other && Equals(other);
    public override int GetHashCode() => (StringValue != null ? StringValue.GetHashCode() : 0);
    public static bool operator ==(Value left, Value right)
      => left.Equals(right);
    public static bool operator !=(Value left, Value right)
      => !(left == right);
  }

  public Node[] Nodes { get; private set; } = [];

  Toml(Node[] nodes)
  {
    Nodes = nodes;
  }

  public static Toml ParseAll(string[] lines)
  {
    var rawLinesLength = lines.Length;
    var nodes = new List<Node>();
    for (long i = 0; i < int.MaxValue; i++)
    {
      lines = ParseNextNode(lines, out var node, out var lineCount);
      i += lineCount;

      if (node != null)
        nodes.Add(node);

      if (lines.Length <= 0)
        break;

      if (i >= int.MaxValue)
        throw new Exception($"Toml Too Many Lines: {rawLinesLength}");
    }
    return new Toml([.. nodes]);
  }

  public static string[] ParseNextNode(string[] restLines, out Node? result, out int lineCount)
  {
    if (restLines.Length <= 0)
    {
      lineCount = 0;
      result = null;
      return restLines;
    }

    bool isLastBlockReady = false;
    string nodeName = "";
    var attrs = new Dictionary<string, Value>();
    var props = new Dictionary<string, Value>();

    var len = restLines.Length;
    var lineIndex = 0;
    for (; lineIndex < len; lineIndex++)
    {
      ReadOnlySpan<char> line = restLines[lineIndex];
      var isNextBlock = line.Length > 0 && line[0] == '[' && line[^1] == ']';
      if (isNextBlock && isLastBlockReady)
      {
        break;
      }
      if (isNextBlock)
      {
        isLastBlockReady = true;
        var isNaming = true;
        var isQuoting = false;
        var attrsList = new List<string>();
        var currAttr = "";
        foreach (var ch in line[1..^1])
        {
          if (isNaming && ch == ' ')
            isNaming = false;
          else if (isNaming)
          {
            nodeName += ch;
            continue;
          }

          if (!isQuoting && ch == '"')
            isQuoting = true;
          if (isQuoting && ch == '"')
            isQuoting = false;
          if (!isQuoting && ch == ' ')
          {
            attrsList.Add(currAttr);
            currAttr = "";
          }
          else
            currAttr += ch;
        }

        if (!string.IsNullOrEmpty(currAttr))
          attrsList.Add(currAttr);

        foreach (var attr in attrsList)
        {
          var firstEq = attr.IndexOf('=');
          if (firstEq < 0)
            continue;
          var attrKey = attr[..firstEq];
          var attrVal = attr[(firstEq + 1)..];
          var isValStr = attrVal.Length >= 2 && attrVal[0] == '"' && attrVal[^1] == '"';
          attrs[attrKey] = new(isValStr ? attrVal[1..^1] : attrVal);
        }
      }
      else if (line.Length > 0)
      {
        var firstEq = line.IndexOf(" = ", StringComparison.Ordinal);
        if (firstEq < 0)
          continue;
        var propKey = line[..firstEq].ToString();
        var propVal = line[(firstEq + 3)..];
        var isValStr = propVal.Length >= 2 && propVal[0] == '"' && propVal[^1] == '"';
        props[propKey] = new((isValStr ? propVal[1..^1] : propVal).ToString());
      }
    }

    lineCount = lineIndex;
    restLines = restLines[Math.Clamp(lineIndex, 1, len)..];
    result = new Node(nodeName, attrs, props);
    return restLines;
  }
}

public class TomlLazy
{
  int _lineCountMax;

  string[] _restLines = [];

  public Toml.Node[] Nodes { get; private set; } = [];

  public Toml.Node? FirstOrDefault(Func<Toml.Node, bool> predicate)
  {
    Toml.Node? result = null;
    var nodeIndex = 0;
    for (var i = 0; i < _lineCountMax; i++)
    {
      if (nodeIndex >= Nodes.Length)
      {
        if (_restLines.Length <= 0)
          break;
        _restLines = Toml.ParseNextNode(_restLines, out var nextNode, out _);
        if (nextNode != null)
        {
          var len = Nodes.Length;
          var newArr = new Toml.Node[len + 1];
          Array.Copy(Nodes, 0, newArr, 0, len);
          newArr[len] = nextNode;
          Nodes = newArr;
        }
        continue;
      }

      var node = Nodes[nodeIndex];

      if (predicate(node))
      {
        result = node;
        break;
      }

      nodeIndex++;
    }
    return result;
  }

  public static TomlLazy Parse(string[] lines)
  {
    return new(lines);
  }

  public TomlLazy ParseAll()
  {

    return this;
  }

  TomlLazy(string[] lines)
  {
    _lineCountMax = lines.Length;
    _restLines = lines;
  }


}