using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Spyro.Editor.Core.Product;
using Spyro.Editor.Core.Updates;

/// <summary>Spyro Multi-Editor's updater and Spyro Editor's, offline: each reads only its own repository and its own
/// release names, starts its versions where it should (the beta at 0.1), and accepts a package only when its README,
/// manifest and app assembly name the same product. A Multi-Editor 0.1 sees 0.2; it is offered nothing from Spyro
/// Editor's release list; Spyro Editor 2.x is offered nothing from the Multi-Editor's; neither accepts the other's
/// package; the legacy beta channel is Spyro Editor's alone.</summary>
internal static class MultiEditorReleaseCases
{
    internal static async Task RunAsync()
    {
        int checks = 0;
        void Check(bool ok, string text) { checks++; if (!ok) throw new InvalidOperationException("Multi-Editor updater: " + text); }
        ProductIdentity multi = ProductIdentity.MultiEditor, editor = ProductIdentity.SpyroEditor;
        string platform = OperatingSystem.IsMacOS() ? "osx-arm64" : "win-x64";
        string AppPath(ProductIdentity product) => OperatingSystem.IsMacOS() ? product.MacAppBundleName + "/Contents/MacOS/Spyro.Editor.App.dll" : "support/app/Spyro.Editor.App.dll";
        byte[] multiDll = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Spyro.Editor.App.MultiEditorFixture.dll"));
        byte[] editorDll = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Spyro.Editor.App.StableFixture.dll"));

        using (var input = new MemoryStream(multiDll))
        {
            var identity = EditorStableAssemblyReleaseIdentityReader.Read(input);
            Check(ReferenceEquals(identity.Product, multi) && identity.PublicVersion.CanonicalVersion == "0.2" && identity.PublicVersion.DisplayName == "Spyro Multi-Editor 0.2",
                "a Multi-Editor assembly is read as Spyro Multi-Editor 0.2");
        }
        using (var input = new MemoryStream(editorDll))
            Check(ReferenceEquals(EditorStableAssemblyReleaseIdentityReader.Read(input).Product, editor), "an assembly without the product attribute is Spyro Editor's");

        EditorStableReleaseVersion.TryParse("0.1", out var m01, multi);
        EditorStableReleaseVersion.TryParse("0.2", out var m02, multi);
        EditorStableReleaseVersion.TryParse("2.5", out var e25, editor);
        EditorStableReleaseVersion.TryParse("2.6", out var e26, editor);
        const string multiRepo = "https://github.com/monty19933-hub/SpyroMultiEditor/releases";
        const string editorRepo = "https://github.com/monty19933-hub/Spyro1Editor/releases";

        string Notes(EditorStableReleaseVersion v) => $"# {v.DisplayName}\n\nOffline updater test.";
        byte[] Package(EditorStableReleaseVersion v, byte[] dll, ProductIdentity appLayout, string? readmeName = null, string? manifestName = null)
        {
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            {
                void Add(string name, byte[] bytes) { var entry = zip.CreateEntry(v.PackageStem + "-" + platform + "/" + name); using var output = entry.Open(); output.Write(bytes); }
                Add("README.txt", Encoding.UTF8.GetBytes((readmeName ?? v.DisplayName) + "\n"));
                Add("CHANGELOG.md", Encoding.UTF8.GetBytes(Notes(v)));
                Add("release-manifest.json", JsonSerializer.SerializeToUtf8Bytes(new { schemaVersion = 3, channel = "stable", publicVersion = v.CanonicalVersion, displayName = manifestName ?? v.DisplayName, internalVersion = v.CanonicalVersion + ".0", platform }));
                Add(AppPath(appLayout), dll);
            }
            return buffer.ToArray();
        }
        object Release(EditorStableReleaseVersion v, byte[] package, string repo, string? name = null, bool prerelease = false)
        {
            string asset = v.PackageStem + "-" + platform + ".zip";
            return new
            {
                name = name ?? v.DisplayName, tag_name = v.ReleaseTag, prerelease, draft = false, body = Notes(v), html_url = $"{repo}/tag/{v.ReleaseTag}",
                assets = new[] { new { name = asset, size = package.Length, digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(package)), browser_download_url = $"{repo}/download/{v.ReleaseTag}/{asset}" } }
            };
        }

        byte[] m02Package = Package(m02, multiDll, multi), e26Package = Package(e26, editorDll, editor);
        object[] multiList = [Release(m02, m02Package, multiRepo), Release(m01, Package(m01, multiDll, multi), multiRepo)];
        object[] editorList =
        [
            Release(e26, e26Package, editorRepo),
            Release(e25, Package(e25, editorDll, editor), editorRepo),
            new { name = "Spyro Editor Beta V7", tag_name = "beta-v7", prerelease = true, draft = false, body = "beta", html_url = editorRepo + "/tag/beta-v7", assets = Array.Empty<object>() },
        ];
        // Strays that must never be offered: a Multi-Editor release in Spyro1Editor, one marked prerelease, one whose
        // name is Spyro Editor's, a Spyro Editor release in the Multi-Editor's repository.
        object[] strays =
        [
            Release(m02, m02Package, editorRepo),
            Release(m02, m02Package, multiRepo, prerelease: true),
            Release(m02, m02Package, multiRepo, name: "Spyro Editor 0.2"),
            Release(e26, e26Package, multiRepo),
        ];

        async Task<(EditorUpdateInfo? Update, Handler Handler)> CheckAsync(ProductIdentity product, EditorStableReleaseVersion current, object[] releases, byte[] download)
        {
            var handler = new Handler(JsonSerializer.Serialize(releases), download);
            using var http = new HttpClient(handler);
            return (await new GitHubStableReleaseUpdateClient(http, product: product).CheckAsync(current), handler);
        }

        // A Multi-Editor 0.1 client: 0.2 from its own list; nothing from Spyro Editor's; nothing once it has 0.2.
        var (offered, listing) = await CheckAsync(multi, m01, [.. strays, .. multiList], m02Package);
        Check(offered?.DisplayName == "Spyro Multi-Editor 0.2" && offered.ReleaseTag == "v0.2" && offered.PublicVersion == "0.2" && offered.Channel == "stable" && !offered.Prerelease &&
              offered.Asset.Name == $"SpyroMultiEditor-V0.2-{platform}.zip" && offered.Asset.DownloadUri.ToString().StartsWith(multiRepo + "/download/", StringComparison.Ordinal),
            "Multi-Editor 0.1 is offered 0.2 from SpyroMultiEditor, past every stray");
        Check(listing.Requests.Single().StartsWith("https://api.github.com/repos/monty19933-hub/SpyroMultiEditor/releases?", StringComparison.Ordinal) &&
              listing.UserAgents.Single().StartsWith("SpyroMultiEditor/V0.1", StringComparison.Ordinal), "it asks only the SpyroMultiEditor repository, as SpyroMultiEditor/V0.1");
        Check((await CheckAsync(multi, m02, [.. strays, .. multiList], m02Package)).Update == null, "Multi-Editor 0.2 sees nothing newer");
        Check((await CheckAsync(multi, m01, editorList, e26Package)).Update == null, "Multi-Editor 0.1 fed Spyro Editor's release list is offered nothing");
        Check((await CheckAsync(multi, m01, strays, m02Package)).Update == null, "Multi-Editor 0.1 is offered no stray");

        // Spyro Editor 2.5: 2.6 from its own list; nothing from the Multi-Editor's, whatever its numbers.
        var (editorOffered, editorListing) = await CheckAsync(editor, e25, [.. strays, .. editorList], e26Package);
        Check(editorOffered?.DisplayName == "Spyro Editor 2.6" && editorOffered.Asset.Name == $"SpyroEditor-V2.6-{platform}.zip" &&
              editorListing.Requests.Single().StartsWith("https://api.github.com/repos/monty19933-hub/Spyro1Editor/releases?", StringComparison.Ordinal) &&
              editorListing.UserAgents.Single().StartsWith("SpyroEditor/V2.5", StringComparison.Ordinal), "Spyro Editor 2.5 is still offered Spyro Editor 2.6 from Spyro1Editor, as before");
        Check((await CheckAsync(editor, e25, multiList, m02Package)).Update == null, "Spyro Editor 2.5 fed the Multi-Editor's release list is offered nothing");
        EditorStableReleaseVersion.TryParse("3.0", out var m30, multi);
        Check((await CheckAsync(editor, e25, [Release(m30, Package(m30, multiDll, multi), editorRepo)], m02Package)).Update == null,
            "Spyro Editor is offered no \"Spyro Multi-Editor 3.0\", even in its own repository");
        Check((await CheckAsync(editor, e25, strays, e26Package)).Update == null, "Spyro Editor is offered no stray (its 2.6 in the Multi-Editor's repository included)");

        // The real next release, 0.1 -> 1.0: a step to a new major number, and 1.0 is a number Spyro Editor's releases
        // had too. Each product keeps to its own: 0.1 is offered 1.0, 1.0 sees nothing newer (Spyro Editor 2.6 is no
        // newer for it), and Spyro Editor 1.0 is offered no Multi-Editor 1.0 wherever it is put.
        EditorStableReleaseVersion.TryParse("1.0", out var m10, multi);
        EditorStableReleaseVersion.TryParse("1.0", out var e10, editor);
        byte[] m10Package = Package(m10, multiDll, multi);
        object[] multi10List = [Release(m10, m10Package, multiRepo), Release(m01, Package(m01, multiDll, multi), multiRepo)];
        var (offered10, _) = await CheckAsync(multi, m01, [.. strays, .. multi10List], m10Package);
        Check(offered10?.DisplayName == "Spyro Multi-Editor 1.0" && offered10.ReleaseTag == "v1.0" && offered10.PublicVersion == "1.0" && !offered10.Prerelease &&
              offered10.Asset.Name == $"SpyroMultiEditor-V1.0-{platform}.zip" && offered10.Asset.DownloadUri.ToString().StartsWith(multiRepo + "/download/", StringComparison.Ordinal),
            "Multi-Editor 0.1 is offered Multi-Editor 1.0");
        Check((await CheckAsync(multi, m10, [.. strays, .. multi10List], m10Package)).Update == null, "Multi-Editor 1.0 sees nothing newer");
        Check((await CheckAsync(multi, m10, [.. editorList], e26Package)).Update == null, "Multi-Editor 1.0 is offered no Spyro Editor release, 2.6 included");
        Check((await CheckAsync(editor, e10, [Release(m10, m10Package, editorRepo), Release(m10, m10Package, multiRepo)], m10Package)).Update == null,
            "Spyro Editor 1.0 is offered no Spyro Multi-Editor 1.0, in either repository");

        // The patch release 1.0.1 (a three-part number): 1.0 and 0.1 are both offered 1.0.1 from the Multi-Editor's own
        // list, past every stray and Spyro Editor's releases; 1.0.1 sees nothing newer (1.0, 0.1 and Spyro Editor 2.6 are
        // no newer for it); Spyro Editor (1.0 and 2.5) is offered no Multi-Editor 1.0.1 in either repository.
        EditorStableReleaseVersion.TryParse("1.0.1", out var m101, multi);
        Check(m101.CanonicalVersion == "1.0.1" && m101.CompareTo(m10) > 0 && m101.PackageStem == "SpyroMultiEditor-V1.0.1", "1.0.1 parses as the Multi-Editor's next release after 1.0");
        byte[] m101Package = Package(m101, multiDll, multi);
        object[] multi101List = [Release(m101, m101Package, multiRepo), Release(m10, m10Package, multiRepo), Release(m01, Package(m01, multiDll, multi), multiRepo)];
        foreach (var from in new[] { m10, m01 })
        {
            var (offered101, listing101) = await CheckAsync(multi, from, [.. strays, .. editorList, .. multi101List], m101Package);
            Check(offered101?.DisplayName == "Spyro Multi-Editor 1.0.1" && offered101.ReleaseTag == "v1.0.1" && offered101.PublicVersion == "1.0.1" && offered101.Channel == "stable" && !offered101.Prerelease &&
                  offered101.Asset.Name == $"SpyroMultiEditor-V1.0.1-{platform}.zip" && offered101.Asset.DownloadUri.ToString() == $"{multiRepo}/download/v1.0.1/SpyroMultiEditor-V1.0.1-{platform}.zip" &&
                  listing101.Requests.Single().StartsWith("https://api.github.com/repos/monty19933-hub/SpyroMultiEditor/releases?", StringComparison.Ordinal),
                $"Multi-Editor {from.CanonicalVersion} is offered Multi-Editor 1.0.1");
        }
        Check((await CheckAsync(multi, m101, [.. strays, .. multi101List], m101Package)).Update == null, "Multi-Editor 1.0.1 sees nothing newer");
        Check((await CheckAsync(multi, m101, [.. editorList], e26Package)).Update == null, "Multi-Editor 1.0.1 is offered no Spyro Editor release, 2.6 included");
        foreach (var current in new[] { e10, e25 })
            Check((await CheckAsync(editor, current, [Release(m101, m101Package, editorRepo), Release(m101, m101Package, multiRepo)], m101Package)).Update == null,
                $"Spyro Editor {current.CanonicalVersion} is offered no Spyro Multi-Editor 1.0.1, in either repository");

        // The patch release 1.0.2: 1.0.1, 1.0 and 0.1 are all offered 1.0.2 from the Multi-Editor's own list, past every
        // stray and Spyro Editor's releases; 1.0.2 sees nothing newer (1.0.1, 1.0, 0.1 and Spyro Editor 2.6 are no newer
        // for it); Spyro Editor (1.0 and 2.5) is offered no Multi-Editor 1.0.2 in either repository.
        EditorStableReleaseVersion.TryParse("1.0.2", out var m102, multi);
        Check(m102.CanonicalVersion == "1.0.2" && m102.CompareTo(m101) > 0 && m102.PackageStem == "SpyroMultiEditor-V1.0.2", "1.0.2 parses as the Multi-Editor's next release after 1.0.1");
        byte[] m102Package = Package(m102, multiDll, multi);
        object[] multi102List = [Release(m102, m102Package, multiRepo), Release(m101, m101Package, multiRepo), Release(m10, m10Package, multiRepo), Release(m01, Package(m01, multiDll, multi), multiRepo)];
        foreach (var from in new[] { m101, m10, m01 })
        {
            var (offered102, listing102) = await CheckAsync(multi, from, [.. strays, .. editorList, .. multi102List], m102Package);
            Check(offered102?.DisplayName == "Spyro Multi-Editor 1.0.2" && offered102.ReleaseTag == "v1.0.2" && offered102.PublicVersion == "1.0.2" && offered102.Channel == "stable" && !offered102.Prerelease &&
                  offered102.Asset.Name == $"SpyroMultiEditor-V1.0.2-{platform}.zip" && offered102.Asset.DownloadUri.ToString() == $"{multiRepo}/download/v1.0.2/SpyroMultiEditor-V1.0.2-{platform}.zip" &&
                  listing102.Requests.Single().StartsWith("https://api.github.com/repos/monty19933-hub/SpyroMultiEditor/releases?", StringComparison.Ordinal),
                $"Multi-Editor {from.CanonicalVersion} is offered Multi-Editor 1.0.2");
        }
        Check((await CheckAsync(multi, m102, [.. strays, .. multi102List], m102Package)).Update == null, "Multi-Editor 1.0.2 sees nothing newer");
        Check((await CheckAsync(multi, m102, [.. editorList], e26Package)).Update == null, "Multi-Editor 1.0.2 is offered no Spyro Editor release, 2.6 included");
        foreach (var current in new[] { e10, e25 })
            Check((await CheckAsync(editor, current, [Release(m102, m102Package, editorRepo), Release(m102, m102Package, multiRepo)], m102Package)).Update == null,
                $"Spyro Editor {current.CanonicalVersion} is offered no Spyro Multi-Editor 1.0.2, in either repository");

        // The first update offered to a 1.0.2 installation must match the 1.0.3 release's tag and asset names.
        EditorStableReleaseVersion.TryParse("1.0.3", out var m103, multi);
        byte[] m103Package = Package(m103, multiDll, multi);
        object[] multi103List = [Release(m103, m103Package, multiRepo), .. multi102List];
        var (offered103, _) = await CheckAsync(multi, m102, [.. strays, .. editorList, .. multi103List], m103Package);
        Check(offered103?.DisplayName == "Spyro Multi-Editor 1.0.3" && offered103.ReleaseTag == "v1.0.3" &&
              offered103.Asset.Name == $"SpyroMultiEditor-V1.0.3-{platform}.zip",
            "Multi-Editor 1.0.2 selects the 1.0.3 update for the current platform");
        Check((await CheckAsync(multi, m103, multi103List, m103Package)).Update == null,
            "Multi-Editor 1.0.3 does not offer to reinstall itself");

        // The first update offered to a 1.0.3 installation must match the 1.0.4 release's tag and asset names.
        EditorStableReleaseVersion.TryParse("1.0.4", out var m104, multi);
        byte[] m104Package = Package(m104, multiDll, multi);
        object[] multi104List = [Release(m104, m104Package, multiRepo), .. multi103List];
        var (offered104, _) = await CheckAsync(multi, m103, [.. strays, .. editorList, .. multi104List], m104Package);
        Check(offered104?.DisplayName == "Spyro Multi-Editor 1.0.4" && offered104.ReleaseTag == "v1.0.4" &&
              offered104.Asset.Name == $"SpyroMultiEditor-V1.0.4-{platform}.zip",
            "Multi-Editor 1.0.3 selects the 1.0.4 update for the current platform");
        Check((await CheckAsync(multi, m104, multi104List, m104Package)).Update == null,
            "Multi-Editor 1.0.4 does not offer to reinstall itself");

        // The first update offered to a 1.0.4 installation must match the 2.0 release's tag and asset names.
        EditorStableReleaseVersion.TryParse("2.0", out var m20, multi);
        byte[] m20Package = Package(m20, multiDll, multi);
        object[] multi20List = [Release(m20, m20Package, multiRepo), .. multi104List];
        var (offered20, _) = await CheckAsync(multi, m104, [.. strays, .. editorList, .. multi20List], m20Package);
        Check(offered20?.DisplayName == "Spyro Multi-Editor 2.0" && offered20.ReleaseTag == "v2.0" &&
              offered20.Asset.Name == $"SpyroMultiEditor-V2.0-{platform}.zip",
            "Multi-Editor 1.0.4 selects the 2.0 update for the current platform");
        Check((await CheckAsync(multi, m20, multi20List, m20Package)).Update == null,
            "Multi-Editor 2.0 does not offer to reinstall itself");

        // The first update offered to a 2.0 installation must match the 2.1 release's tag and asset names.
        EditorStableReleaseVersion.TryParse("2.1", out var m21, multi);
        byte[] m21Package = Package(m21, multiDll, multi);
        object[] multi21List = [Release(m21, m21Package, multiRepo), .. multi20List];
        var (offered21, _) = await CheckAsync(multi, m20, [.. strays, .. editorList, .. multi21List], m21Package);
        Check(offered21?.DisplayName == "Spyro Multi-Editor 2.1" && offered21.ReleaseTag == "v2.1" &&
              offered21.Asset.Name == $"SpyroMultiEditor-V2.1-{platform}.zip",
            "Multi-Editor 2.0 selects the 2.1 update for the current platform");
        Check((await CheckAsync(multi, m21, multi21List, m21Package)).Update == null,
            "Multi-Editor 2.1 does not offer to reinstall itself");

        // The first update offered to a 2.1 installation must match the 2.1.1 release's tag and asset names.
        EditorStableReleaseVersion.TryParse("2.1.1", out var m211, multi);
        byte[] m211Package = Package(m211, multiDll, multi);
        object[] multi211List = [Release(m211, m211Package, multiRepo), .. multi21List];
        var (offered211, _) = await CheckAsync(multi, m21, [.. strays, .. editorList, .. multi211List], m211Package);
        Check(offered211?.DisplayName == "Spyro Multi-Editor 2.1.1" && offered211.ReleaseTag == "v2.1.1" &&
              offered211.Asset.Name == $"SpyroMultiEditor-V2.1.1-{platform}.zip",
            "Multi-Editor 2.1 selects the 2.1.1 update for the current platform");
        Check((await CheckAsync(multi, m211, multi211List, m211Package)).Update == null,
            "Multi-Editor 2.1.1 does not offer to reinstall itself");

        // The first update offered to a 2.1.1 installation must match this release's tag and asset names.
        EditorStableReleaseVersion.TryParse("2.1.2", out var m212, multi);
        byte[] m212Package = Package(m212, multiDll, multi);
        object[] multi212List = [Release(m212, m212Package, multiRepo), .. multi211List];
        var (offered212, _) = await CheckAsync(multi, m211, [.. strays, .. editorList, .. multi212List], m212Package);
        Check(offered212?.DisplayName == "Spyro Multi-Editor 2.1.2" && offered212.ReleaseTag == "v2.1.2" &&
              offered212.Asset.Name == $"SpyroMultiEditor-V2.1.2-{platform}.zip",
            "Multi-Editor 2.1.1 selects the 2.1.2 update for the current platform");
        Check((await CheckAsync(multi, m212, multi212List, m212Package)).Update == null,
            "Multi-Editor 2.1.2 does not offer to reinstall itself");

        // The download: the Multi-Editor's package verifies; one with another product's README, manifest or app does not.
        string root = Path.Combine(Path.GetTempPath(), "spyro-multi-update-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var handler = new Handler("[]", m02Package))
            using (var http = new HttpClient(handler))
            {
                var client = new GitHubStableReleaseUpdateClient(http, product: multi);
                string path = await client.DownloadVerifiedAsync(offered!, Path.Combine(root, "ok"));
                Check(Path.GetFileName(path) == $"SpyroMultiEditor-V0.2-{platform}.zip" && handler.UserAgents.Single().StartsWith("SpyroMultiEditor/V0.2", StringComparison.Ordinal), "the Multi-Editor's 0.2 package downloads and verifies");
                string notes = await GitHubStableReleaseUpdateClient.WriteChangelogAsync(offered!, Path.Combine(root, "ok"), product: multi);
                Check(Path.GetFileName(notes) == "SpyroMultiEditor-V0.2-CHANGELOG.txt" && File.ReadLines(notes).First() == "Spyro Multi-Editor 0.2", "its changelog is named after the product");
            }
            async Task Refused(ProductIdentity product, EditorUpdateInfo update, byte[] package, string what)
            {
                var u = update with { Asset = update.Asset with { Size = package.Length, Sha256 = Convert.ToHexStringLower(SHA256.HashData(package)) } };
                using var handler = new Handler("[]", package);
                using var http = new HttpClient(handler);
                string dest = Path.Combine(root, Guid.NewGuid().ToString("N"));
                try { await new GitHubStableReleaseUpdateClient(http, product: product).DownloadVerifiedAsync(u, dest); }
                catch (InvalidDataException) { Check(!Directory.Exists(dest) || !Directory.EnumerateFiles(dest).Any(), "a refused package leaves nothing: " + what); return; }
                throw new InvalidOperationException("Multi-Editor updater: accepted " + what);
            }
            await Refused(multi, offered!, Package(m02, editorDll, multi), "a Multi-Editor 0.2 package holding Spyro Editor's app");
            if (OperatingSystem.IsMacOS())
                await Refused(multi, offered!, Package(m02, multiDll, editor), "a Multi-Editor package laid out as Spyro Editor.app");
            await Refused(multi, offered!, Package(m02, multiDll, multi, readmeName: "Spyro Editor 0.2"), "a Multi-Editor package whose README names Spyro Editor");
            await Refused(multi, offered!, Package(m02, multiDll, multi, manifestName: "Spyro Editor 0.2"), "a Multi-Editor package whose manifest names Spyro Editor");
            await Refused(editor, editorOffered!, Package(e26, multiDll, editor), "a Spyro Editor 2.6 package holding the Multi-Editor's app");
            try { await new GitHubStableReleaseUpdateClient(new HttpClient(new Handler("[]", m02Package)), product: editor).DownloadVerifiedAsync(offered!, Path.Combine(root, "cross")); throw new InvalidOperationException("Multi-Editor updater: Spyro Editor accepted a Multi-Editor update"); }
            catch (InvalidDataException) { checks++; }
            try { GitHubStableReleaseUpdateClient.RequireUpdateVersion(offered!, editor); throw new InvalidOperationException("Multi-Editor updater: a Multi-Editor update passed as Spyro Editor's"); }
            catch (InvalidDataException) { checks++; }
            try { GitHubStableReleaseUpdateClient.RequireUpdateVersion(editorOffered!, multi); throw new InvalidOperationException("Multi-Editor updater: a Spyro Editor update passed as the Multi-Editor's"); }
            catch (InvalidDataException) { checks++; }
            try { _ = await new GitHubStableReleaseUpdateClient(new HttpClient(new Handler("[]", [])), product: multi).CheckAsync(e25); throw new InvalidOperationException("Multi-Editor updater: checked with another product's version"); }
            catch (ArgumentException) { checks++; }
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        // The legacy beta channel (Beta V2-V6) is Spyro Editor's history only: the Multi-Editor never asks it.
        using (var handler = new Handler("[]", []))
        using (var http = new HttpClient(handler))
        {
            Check(await new GitHubReleaseUpdateClient(http, product: multi).CheckAsync(6) == null && handler.Requests.Count == 0, "the Multi-Editor never consults the beta channel");
            try { await new GitHubReleaseUpdateClient(http, product: multi).DownloadVerifiedAsync(offered! with { Channel = "beta", BetaVersion = 7 }, root); throw new InvalidOperationException("Multi-Editor updater: beta download allowed"); }
            catch (InvalidDataException) { checks++; }
        }
        Console.WriteLine($"MULTI_EDITOR_UPDATE_OK checks={checks} network=false");
    }

    private sealed class Handler(string releases, byte[] bytes) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public List<string> UserAgents { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            bool listing = request.RequestUri.Host == "api.github.com";
            if (listing) Requests.Add(url);
            UserAgents.Add(request.Headers.UserAgent.ToString());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = listing ? new StringContent(releases) : new ByteArrayContent(bytes) });
        }
    }
}
