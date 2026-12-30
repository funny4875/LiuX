using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
class DirectSpecialTests {
 static void Require(bool x,string message){if(!x)throw new Exception(message);}
 static void Set(object o,string name,object value){typeof(InputBar).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(o,value);}
 static List<string> Get(object o,string code){Set(o,"buffer",code);return (List<string>)typeof(InputBar).GetMethod("Candidates",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(o,null);}
 static void Main(){
  string dir=Path.Combine(Path.GetTempPath(),"liux-direct-"+Guid.NewGuid());Directory.CreateDirectory(dir);
  try{
   var special=new SpecialCodes(dir); special.Save("ab\tfirst special\nab\tsecond special\nzzzzzz\tlong value\nid1\tnumber value\ncmd#\tcommand\n,\tcomma special\n");
   var bar=(InputBar)FormatterServices.GetUninitializedObject(typeof(InputBar));
   Set(bar,"specialCodes",special); Set(bar,"table",new Dictionary<string,List<char>>{{"ab",new List<char>{'\u4e00','\u4e8c'}},{"xy",new List<char>{'\u4e09'}}});
   Set(bar,"liuPrefixes",new HashSet<string>{"a","x"});
   var a=Get(bar,"ab");Require(a.Count==4&&a[0]=="\u4e00"&&a[1]=="\u4e8c"&&a[2]=="first special"&&a[3]=="second special","ordering");
   a=Get(bar,"zzzzzz");Require(a.Count==1&&a[0]=="long value","long code");
   a=Get(bar,"xy");Require(a.Count==1&&a[0]=="\u4e09","ordinary code");
   a=Get(bar,",");Require(a.Count==2&&a[0]=="\uff0c"&&a[1]=="comma special","punctuation");
   Require(special.HasPrefix("ID1")&&special.HasPrefix("cmd#")&&special.HasPrefix("zzzzz")&&!special.HasPrefix("id2"),"prefix");
   Console.WriteLine("Direct special-code ordering, duplicates, prefixes and punctuation passed");
  } finally {Directory.Delete(dir,true);}
 }
}
