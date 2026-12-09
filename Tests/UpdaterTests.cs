namespace BlockCircuit;

public static class UpdaterTests
{
    public static void Run()
    {
        int checks=0;
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);Console.WriteLine("PASS: "+message);checks++;}
        Check(Updater.ParseBuild("0.1.33+abcdef")==33&&Updater.ParseBuild("1.0.29")==29,"build number is read from the CI assembly version (0.1.N and the older 1.0.N)");
        Check(Updater.ParseBuild("1.0.0")==0&&Updater.ParseBuild(null)==0&&Updater.ParseBuild("2.0.5")==0,"local and unknown versions never self-update");
        string json="""{"tag_name":"main-31-1","assets":[{"name":"BlockCircuit-client-win-x64.msi.sha256","browser_download_url":"https://x/s"},{"name":"BlockCircuit-client-win-x64.msi","browser_download_url":"https://x/m"},{"name":"other","browser_download_url":"https://x/o"}]}""";
        var r=Updater.ParseRelease(json);
        Check(r is {Build:31,Msi:"https://x/m",Sha:"https://x/s"},"release JSON yields build, installer and checksum URLs");
        Check(Updater.ParseRelease("""{"tag_name":"main-31-1","assets":[{"name":"x","browser_download_url":"https://x/x"}]}""") is null,"a release without an installer is ignored");
        Check(Updater.ParseRelease("""{"tag_name":"build-5","assets":[]}""") is null,"a release with a foreign tag is ignored");
        Console.WriteLine($"Updater tests passed: {checks}");
    }
}
