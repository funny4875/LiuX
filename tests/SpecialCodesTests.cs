using System;
using System.IO;
using System.Text;
class TestSpecial {
 static void Main(){
  var rows=SpecialCodes.Parse("====\r\nccsh\t範例學校\r\nGB, 6911168EE\r\nYMAIL\ta@x\r\nYMAIL\tb@x\r\nID1\texample-id\r\n====\r\n");
  if(rows.Count!=5 || rows[1].Key!="GB," || rows[0].Value!="範例學校") throw new Exception("parse");
  var dir=Path.Combine(Path.GetTempPath(),"liux-test-"+Guid.NewGuid()); Directory.CreateDirectory(dir);
  var store=new SpecialCodes(dir); store.Save(SpecialCodes.Format(rows)); store=new SpecialCodes(dir);
  if(store.Find("ymail").Count!=2 || store.Find("GB,")[0]!="6911168EE") throw new Exception("save/find");
  var f=Path.Combine(dir,"big5.txt"); File.WriteAllText(f,"NAME\t測試姓名",Encoding.GetEncoding(950)); if(!SpecialCodes.ReadText(f).Contains("測試姓名")) throw new Exception("big5");
  bool invalid=false; try{SpecialCodes.Parse("badline");}catch(FormatException){invalid=true;} if(!invalid)throw new Exception("invalid");
  Directory.Delete(dir,true); Console.WriteLine("Special code tests passed");
 }
}
