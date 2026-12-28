// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;

namespace ApiTrialTests {
	public static class RepoFile {
		///<summary>The checkout, for a run from a copy of the test folder elsewhere (tools/ApiTrial/Run-ApiTrial.ps1).</summary>
		public const string VARIABLE_ROOT="OPMS_API_TRIAL_ROOT";

		///<summary>A file or folder of the repository, found upwards from the test assembly.</summary>
		public static string Find(params string[] arrayParts) {
			string? root=Environment.GetEnvironmentVariable(VARIABLE_ROOT);
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(string.IsNullOrEmpty(root) ? AppContext.BaseDirectory : root!);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				string path=Path.Combine(new[] { directoryInfo.FullName }.Concat(arrayParts).ToArray());
				if(File.Exists(path) || Directory.Exists(path)) {
					return path;
				}
			}
			throw new FileNotFoundException("Not found above the test folder: "+string.Join("/",arrayParts));
		}
	}
}
