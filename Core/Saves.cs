using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
namespace TinySweet.Sim;

public static class Saves
{
    private static readonly JsonSerializerOptions Options=new() { IgnoreReadOnlyProperties=true };
    public static byte[] Encode(World world)
    {
        world.Validate();
        return JsonSerializer.SerializeToUtf8Bytes(world,Options);
    }
    public static string Digest(World world)
    {
        using var hash=SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(Encode(world))).Replace("-","");
    }

    public static void Save(World world,string path)
    {
        var data=Encode(world);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using(var file=new FileStream(path+".tmp",FileMode.Create,FileAccess.Write,FileShare.None))
        {
            file.Write(data);
            file.Flush(true);
        }
        if(File.Exists(path))
        {
            // A damaged primary must never replace the last good backup.
            bool valid=TryRead(path,out _);
            if(valid) File.Replace(path+".tmp",path,path+".bak");
            else File.Replace(path+".tmp",path,null);
        }
        else File.Move(path+".tmp",path);
    }

    private static bool TryRead(string path,out World? result)
    {
        result=null;
        if(!File.Exists(path)) return false;
        try
        {
            var w=JsonSerializer.Deserialize<World>(File.ReadAllBytes(path),Options);
            if(w==null) return false;
            if(w.Version==1)
            {
                if(w.Items==null || w.Raid==null || w.Places==null || w.Items.Any(pair=>pair.Value==null))return false;
                w.Raid.Validate();
                w.Upgrade();
            }
            if(w.Version==2)
            {
                w.Version=3;
                if(w.Town!=null && w.Town.Book is {Count:0})w.Town.Opening=w.Credits;
            }
            if(w.Version is 3 or 4)
            {
                w.ValidateState(w.Version);
                w.History.RemoveAll(line=>Regex.IsMatch(line,
                    @"^第[0-9]+天 [0-9]{2}:[0-9]{2}  (拾荒者带走|旧货商收购|路人带走) .+ #[0-9]+$"));
                w.UpgradeSociety();
                w.Version=5;
            }
            w.Validate();
            result=w;
            return true;
        }
        catch(Exception e) when(e is JsonException or InvalidDataException) { return false; }
    }

    public static World Load(string path,out bool backup)
    {
        backup=false;
        if(TryRead(path,out var world)) return world!;
        backup=true;
        if(TryRead(path+".bak",out world)) return world!;
        throw new InvalidDataException("No valid save.");
    }
}
