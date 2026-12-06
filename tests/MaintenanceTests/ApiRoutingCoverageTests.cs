// MAINT-API-1 (docs/specs/maintenance-api.md, section 5): every method of the program that reads or writes the five maintenance tables routes
// to the OpenPMS API first, so with the area on nothing reaches them directly. A source scan: a new method that touches a table without the
// routing line fails here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MaintenanceTests {
	[TestClass]
	public class ApiRoutingCoverageTests {
		private const string ROUTING_LINE="Api.ApiRouting.IsRouted(Api.ApiArea.Maintenance)";
		private static readonly Regex _regexAccess=new Regex(
			@"Crud\.Maint(Item|Step|Field|Record|RecordValue)Crud\.|\b(FROM|INTO|UPDATE|JOIN)\s+maint(item|step|field|record|recordvalue)\b",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		private static readonly Regex _regexMethod=new Regex(@"^\t\t(public|internal|private) static [^=;]*\(",RegexOptions.CultureInvariant);

		private static string RepoRoot() {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
			while(directoryInfo!=null) {
				if(File.Exists(Path.Combine(directoryInfo.FullName,"LICENSE")) && File.Exists(Path.Combine(directoryInfo.FullName,"NOTICE"))) {
					return directoryInfo.FullName;
				}
				directoryInfo=directoryInfo.Parent;
			}
			Assert.Fail("Repository root not found above "+AppDomain.CurrentDomain.BaseDirectory);
			return "";
		}

		[TestMethod]
		public void EveryMethodThatTouchesTheTables_RoutesFirst() {
			string root=RepoRoot();
			List<string> listFiles=new[] { "OpenPmsDentalBusiness","OpenPmsDental" }
				.SelectMany(x => Directory.EnumerateFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"Crud"+Path.DirectorySeparatorChar,StringComparison.Ordinal)
					&& !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar,StringComparison.Ordinal)
					&& !x.Contains("ForkMigrations",StringComparison.Ordinal)//Schema steps create the tables; they run before any area is on.
					&& !x.EndsWith("SchemaVerifier.cs",StringComparison.Ordinal))
				.ToList();
			List<string> listMissing=new List<string>();
			int countMethods=0;
			foreach(string file in listFiles) {
				string[] arrayLines=File.ReadAllLines(file);
				string methodName="";
				int indexMethodStart=-1;
				HashSet<int> hashSetChecked=new HashSet<int>();
				for(int i=0;i<arrayLines.Length;i++) {
					if(_regexMethod.IsMatch(arrayLines[i])) {
						methodName=arrayLines[i].Trim();
						indexMethodStart=i;
					}
					if(!_regexAccess.IsMatch(arrayLines[i]) || arrayLines[i].TrimStart().StartsWith("//",StringComparison.Ordinal)) {
						continue;
					}
					if(indexMethodStart<0 || !hashSetChecked.Add(indexMethodStart)) {
						continue;
					}
					countMethods++;
					bool isRouted=arrayLines.Skip(indexMethodStart).Take(i-indexMethodStart).Any(x => x.Contains(ROUTING_LINE,StringComparison.Ordinal));
					if(!isRouted) {
						listMissing.Add(Path.GetRelativePath(root,file)+": "+methodName);
					}
				}
			}
			Assert.IsTrue(countMethods>=15,"The scan found the maintenance methods ("+countMethods+").");
			Assert.AreEqual(0,listMissing.Count,"Route these to the OpenPMS API before touching the tables:\n"+string.Join("\n",listMissing));
		}
	}
}
