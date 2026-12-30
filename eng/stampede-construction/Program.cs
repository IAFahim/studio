using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using NUnit.Framework;
using Studio.Showcase.Tests;
class Program
{
 static int Main()
 {
  Console.WriteLine("Py="+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Py.World).Assembly.Location)))+" Character="+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Py.Character.CharacterSystem).Assembly.Location))));
  int pass=0,fail=0;
  foreach(var type in new[]{typeof(StudioStampedeTests),typeof(StampedeConstructionTests)})
  foreach(var m in type.GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly))
  {
   bool cases=false;
   foreach(var row in m.GetCustomAttributes<TestCaseAttribute>()){cases=true;Run(type,m,row.Arguments);}
   if(!cases&&m.GetCustomAttribute<TestAttribute>()!=null)Run(type,m,Array.Empty<object>());
  }
  void Run(Type type,MethodInfo m,object[] values)
  {
   string name=m.Name+"("+string.Join(",",values)+")";
   try{m.Invoke(Activator.CreateInstance(type),values);Console.WriteLine("PASS "+name);pass++;}
   catch(Exception e){Console.WriteLine("FAIL "+name+" "+(e.InnerException??e));fail++;}
  }
  Console.WriteLine($"TOTAL {pass}/{pass+fail}");return fail==0?0:1;
 }
}
