// A made-up self-contained build of the program in a folder (S3b-7; docs/port-notes/S3b-7.md), for the tests of releases: their runtime part, publishing and pulling.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness;

namespace ReleaseFlowTests {
	///<summary>A synthetic self-contained build in a folder, as the SDK writes one: the programs' apphosts, assemblies and .deps.json files at the
	///top, the helper in Helper32\, and the runtime files their .deps.json files name from the runtime packs, each with text that names its runtime
	///identifier and version (so another version gives other bytes and another key).</summary>
	internal static class SyntheticBuild {
		public static readonly string[] ArrayRuntimeX64=new[] { "coreclr.dll","hostfxr.dll","hostpolicy.dll","System.Private.CoreLib.dll","System.Windows.Forms.dll" };
		public static readonly string[] ArrayRuntimeX86=new[] { "coreclr.dll","hostfxr.dll","hostpolicy.dll","System.Private.CoreLib.dll","System.Windows.Forms.dll" };

		///<summary>Writes the build into the folder (created when missing). versionCopier and versionHelper default to version; programSalt changes
		///the program's own files (a rebuild of the program on the same runtime).</summary>
		public static void Write(string folder,string version,string versionHelper=null,string versionCopier=null,string programSalt="") {
			Directory.CreateDirectory(folder);
			Directory.CreateDirectory(Path.Combine(folder,"Helper32"));
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.exe"),"synthetic apphost "+programSalt);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.dll"),"synthetic program "+programSalt);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDentalBusiness.dll"),"synthetic business layer "+programSalt);
			File.WriteAllText(Path.Combine(folder,"OpenPmsDental.deps.json"),Deps("OpenPmsDental","win-x64",version,ArrayRuntimeX64));
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.exe"),"synthetic copier apphost "+programSalt);
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.dll"),"synthetic copier "+programSalt);
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.runtimeconfig.json"),"{ \"runtimeOptions\": { \"includedFrameworks\": [ { \"name\": "
				+"\"Microsoft.NETCore.App\", \"version\": \""+(versionCopier??version)+"\" } ] } }");
			File.WriteAllText(Path.Combine(folder,"UpdateFileCopier.deps.json"),Deps("UpdateFileCopier","win-x64",versionCopier??version,
				ArrayRuntimeX64.Take(4).ToArray()));
			File.WriteAllText(Path.Combine(folder,"Helper32","OpenPmsDentalHelper32.exe"),"synthetic helper apphost "+programSalt);
			File.WriteAllText(Path.Combine(folder,"Helper32","OpenPmsDentalHelper32.dll"),"synthetic helper "+programSalt);
			File.WriteAllText(Path.Combine(folder,"Helper32","OpenPmsDentalHelper32.deps.json"),Deps("OpenPmsDentalHelper32","win-x86",versionHelper??version,
				ArrayRuntimeX86));
			foreach(string fileName in ArrayRuntimeX64) {
				File.WriteAllText(Path.Combine(folder,fileName),"synthetic runtime "+fileName+" win-x64 "+version);
			}
			foreach(string fileName in ArrayRuntimeX86) {
				File.WriteAllText(Path.Combine(folder,"Helper32",fileName),"synthetic runtime "+fileName+" win-x86 "+(versionHelper??version));
			}
		}

		///<summary>A .deps.json as the SDK writes it for a self-contained program: its project library and the two runtime packs (NETCore with all
		///but the last file, WindowsDesktop with the last), each a library of type runtimepack whose runtime and native assets are the files.
		///</summary>
		public static string Deps(string name,string rid,string version,string[] arrayFiles) {
			string target=".NETCoreApp,Version=v10.0/"+rid;
			string packNetCore="runtimepack.Microsoft.NETCore.App.Runtime."+rid+"/"+version;
			string packDesktop="runtimepack.Microsoft.WindowsDesktop.App.Runtime."+rid+"/"+version;
			Func<IEnumerable<string>,string> funcAssets=listFiles => string.Join(",",listFiles.Select(x => "\"runtimes/"+rid+"/lib/net10.0/"+x+"\": {}"));
			List<string> listNetCore=arrayFiles.Take(Math.Max(1,arrayFiles.Length-1)).ToList();
			List<string> listDesktop=arrayFiles.Skip(listNetCore.Count).ToList();
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append("{ \"runtimeTarget\": { \"name\": \""+target+"\", \"signature\": \"\" }, \"targets\": { \".NETCoreApp,Version=v10.0\": {}, \""
				+target+"\": { \""+name+"/1.0.0\": { \"runtime\": { \""+name+".dll\": {} } }, ");
			stringBuilder.Append("\""+packNetCore+"\": { \"runtime\": { "+funcAssets(listNetCore.Where(x => !x.StartsWith("host") && x!="coreclr.dll"))
				+" }, \"native\": { "+string.Join(",",listNetCore.Where(x => x.StartsWith("host") || x=="coreclr.dll").Select(x => "\""+x+"\": {}"))+" } }");
			if(listDesktop.Count>0) {
				stringBuilder.Append(", \""+packDesktop+"\": { \"runtime\": { "+funcAssets(listDesktop)+" } }");
			}
			stringBuilder.Append(" } }, \"libraries\": { \""+name+"/1.0.0\": { \"type\": \"project\", \"serviceable\": false, \"sha512\": \"\" }, \""+packNetCore
				+"\": { \"type\": \"runtimepack\", \"serviceable\": false, \"sha512\": \"\" }");
			if(listDesktop.Count>0) {
				stringBuilder.Append(", \""+packDesktop+"\": { \"type\": \"runtimepack\", \"serviceable\": false, \"sha512\": \"\" }");
			}
			stringBuilder.Append(" } }");
			return stringBuilder.ToString();
		}

		///<summary>Copies every file of folderFrom (the top and Helper32\) into folderTo, as UpdateFileCopier copies a download into the
		///installation folder, but the two manifests; listSkip names relative paths left out (a copy that did not finish).</summary>
		public static void CopyLikeTheCopier(string folderFrom,string folderTo,params string[] arraySkip) {
			foreach(string path in Directory.GetFiles(folderFrom,"*",SearchOption.AllDirectories)) {
				string relative=path.Substring(folderFrom.TrimEnd('\\').Length+1);
				if(relative.Equals(ReleaseManifest.FILE_NAME,StringComparison.OrdinalIgnoreCase)
					|| relative.Equals(ReleaseRuntimePart.MANIFEST_FILE_NAME,StringComparison.OrdinalIgnoreCase)
					|| arraySkip.Contains(relative,StringComparer.OrdinalIgnoreCase))
				{
					continue;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folderTo,relative)));
				File.Copy(path,Path.Combine(folderTo,relative),true);
			}
		}
	}
}
