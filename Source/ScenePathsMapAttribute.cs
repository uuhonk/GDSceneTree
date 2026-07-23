using System;

namespace GDSceneTree;

[AttributeUsage(AttributeTargets.Class)]
public class ScenePathsMapAttribute : Attribute
{
  public string BaseDir;
  public string DictName;
  public ScenePathsMapAttribute(string baseDir = "", string dictName = "Dictionary")
  {
    BaseDir = baseDir;
    DictName = dictName;
  }
}