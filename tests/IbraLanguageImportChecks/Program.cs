using AmericasLauncher.Services;
var root=Path.Combine(Path.GetTempPath(), "ibra-ar-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try{
    var mods=Path.Combine(root,"mods");
    Directory.CreateDirectory(Path.Combine(mods,"vicex","lang"));
    File.WriteAllText(Path.Combine(mods,"vicex.dll"),"fixture");
    var old=Path.Combine(mods,"vicex","lang","ar.txt");
    File.WriteAllText(old,"previous");
    var settings=Path.Combine(mods,"vicex","settings.ini");
    File.WriteAllText(settings,"unchanged");
    var pack=Path.Combine(root,"ar.txt");
    File.WriteAllText(pack,"language: العربية\n"+string.Join("\n",Enumerable.Range(1,150).Select(i=>$"Test {i} = اختبار {i}"))+"\n");
    if(TrainerLanguageImport.Apply(mods,pack)!=150)throw new Exception("Wrong count");
    if(!File.ReadAllBytes(old).SequenceEqual(File.ReadAllBytes(pack)))throw new Exception("Data mismatch");
    var backups=Directory.GetFiles(Path.GetDirectoryName(old)!,"ar.txt.*.bak");
    if(backups.Length!=1 || File.ReadAllText(backups[0])!="previous")throw new Exception("Missing backup");
    if(File.ReadAllText(settings)!="unchanged")throw new Exception("Changed settings");
    File.WriteAllText(pack,"invalid");
    try{TrainerLanguageImport.Apply(mods,pack);throw new Exception("Accepted bad pack");}catch(IOException){}
    Console.WriteLine("PASS: Arabic language import, exact bytes, backup, invalid file refusal, settings unchanged.");
}finally{Directory.Delete(root,true);}
