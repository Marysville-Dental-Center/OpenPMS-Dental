// READS-SETUP (docs/port-notes/READS-SETUP.md, section 13): the list of program link settings from the OpenPMS API is without every password and key, and reading one stops with an error. LeftOutReadersTests finds who
// reads a COLUMN that a list is without; here it is the ROWS of one column. So every source file that names such a setting, or its marks, is listed in untold-property-readers.tsv with how it does without the
// value. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class UntoldPropertyReadersTests {
		///<summary>The settings that are stored and not told, by the name in their row (programproperty.PropertyDesc). A new credential is added here.</summary>
		private static readonly string[] _arrayNames={
			"API Key","API Secret","AuthKey","Bamboo Client Key","Bamboo Client Password","Bamboo Password","California PDMP Password","CareCreditOAuthToken","Client Key","Client Secret",
			"Consumer Secret","DoseSpot Clinic Key","DoseSpot Subscription Key","Dropbox API Token","EdgeExpressAuthKey","EdgeExpressXWebAuthKey","Enter your API Token",
			"Enter your API Token (required)","Enter your DemandForce license key (required)","FTP Password","GlobalPaymentsV2AppKey","Illinois PDMP Password","Kentucky PDMP Password",
			"Key From CallFire","Maryland PDMP Password","NewCrop Password","PDMP Password","Password","Patient Portal Payments Token","PaySimple API Key","Realm ID","Refresh Token","SftpPassword",
			"UserPassword","Utah PDMP Password","Washington PDMP Password" };
		///<summary>The service's own list (SECRET_WORDS of its setup_programs.rs): it tells no setting that has one of these in its name, whether or not the row is marked. The same words here, so that no
		///setting is thought to be told that isn't. A change there belongs here too.</summary>
		private static readonly string[] _arrayWords={ "password","secret","authkey","auth key","apikey","api key","appkey","client key","clinic key","subscription key","oauthtoken","api token",
			"refresh token","payments token","license key","key from callfire" };
		private static readonly string[] _arrayStates={ "asks","server","writes","none","open" };
		private static readonly Regex _regexSkip=new Regex(@"(?i)^(tests|tools|UnitTests\w*|NoHqTests|DocumentationBuilder|PluginExample|third-party)/|/(Generated|Crud|obj|bin)/|\.designer\.cs$|/ConvertDatabases");
		///<summary>A file that has nothing to do with the settings of program links names other passwords.</summary>
		private static readonly Regex _regexOfLinks=new Regex(@"\bProgramPropert(?:y|ies)\b|\bVendorCredentials\b|\bProgramLink(?:Secrets|Credential)");
		///<summary>Files with the names of settings.</summary>
		private static readonly Regex _regexOfSettings=new Regex(@"\bProgramPropert(?:y|ies)\b|\bVendorCredentials\b|\bPropertyDescs?\b");
		private static readonly Regex _regexMark=new Regex(@"\.(?:IsMasked|IsHighSecurity)\b");
		private static readonly Regex _regexNamed=new Regex("\\b(?:const|static) string (\\w+)\\s*=\\s*\"([^\"\\\\]*)\"");

		///<summary>The program's own source files, by their path in the repository.</summary>
		private static Dictionary<string,string> ReadSources() {
			string root=ApiAreaTests.FindRepoRoot();
			return Directory.EnumerateDirectories(root).Where(x => !Path.GetFileName(x).StartsWith('.')).SelectMany(x => Directory.EnumerateFiles(x,"*.cs",new EnumerationOptions { RecurseSubdirectories=true,
				AttributesToSkip=FileAttributes.ReparsePoint })).Select(x => Path.GetRelativePath(root,x).Replace('\\','/')).Where(x => !_regexSkip.IsMatch(x))
				.ToDictionary(x => x,x => File.ReadAllText(Path.Combine(root,x)));
		}

		///<summary>The lines of each file, by its name, that have the name of such a setting, as text or by its constant, or the marks of a credential. A line that is only a comment is none.</summary>
		private static SortedDictionary<string,int> FindReaders() {
			Dictionary<string,string> dictTexts=ReadSources();
			List<(string file,string constant)> listConstants=dictTexts.SelectMany(x => _regexNamed.Matches(x.Value).Where(y => _arrayNames.Contains(y.Groups[2].Value))
				.Select(y => (x.Key,y.Groups[1].Value))).ToList();
			string constants="(?:"+string.Join("|",listConstants.Select(x => x.constant).Distinct())+@")\b";
			Regex regexText=new Regex("\"(?:"+string.Join("|",_arrayNames.Select(Regex.Escape))+")\"");
			Regex regexConstant=new Regex(@"\b\w*(?:Prop|Desc|Config|Settings|Program|Addresses|GlobalPaymentsV2|Pearl|CareCredit|TransWorld|EdgeExpress)\w*\."+constants);
			SortedDictionary<string,int> sortedDictFound=new SortedDictionary<string,int>(StringComparer.Ordinal);
			foreach((string file,string text) in dictTexts.Where(x => _regexOfLinks.IsMatch(x.Value))) {
				string constantsOwn=string.Join("|",listConstants.Where(x => x.file==file).Select(x => x.constant).Distinct());
				Regex? regexOwn=constantsOwn=="" ? null : new Regex(@"(?<![.\w])(?:"+constantsOwn+@")\b");
				int count=text.Split('\n').Select(x => x.Trim()).Count(x => !x.StartsWith("//",StringComparison.Ordinal)
					&& (regexText.IsMatch(x) || _regexMark.IsMatch(x) || regexConstant.IsMatch(x) || regexOwn?.IsMatch(x)==true));
				if(count>0) {
					string name=file.Substring(file.LastIndexOf('/')+1);
					sortedDictFound[name]=count+(sortedDictFound.TryGetValue(name,out int countOther) ? countOther : 0);
				}
			}
			return sortedDictFound;
		}

		private static List<string[]> ReadNamed() {
			return File.ReadAllLines(Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests","untold-property-readers.tsv")).Where(x => x!="" && !x.StartsWith("#",StringComparison.Ordinal))
				.Select(x => x.Split('\t')).ToList();
		}

		[TestMethod]
		public void EveryFileThatNamesASettingThatIsNotTold_IsListed_WithHowItDoesWithoutTheValue() {
			List<string[]> listNamed=ReadNamed();
			Assert.IsTrue(listNamed.All(x => x.Length==4 && int.TryParse(x[1],out int _) && _arrayStates.Contains(x[2]) && x[3]!=""),"File, lines, how and a word about it.");
			SortedDictionary<string,int> sortedDictFound=FindReaders();
			Assert.IsTrue(sortedDictFound.ContainsKey("FormXchargeSetup.cs"),"The search finds what is there.");
			Assert.AreEqual(string.Join("\r\n",listNamed.Select(x => x[0]+"\t"+x[1]).OrderBy(x => x,StringComparer.Ordinal)),
				string.Join("\r\n",sortedDictFound.Select(x => x.Key+"\t"+x.Value).OrderBy(x => x,StringComparer.Ordinal)),
				"The OpenPMS API doesn't tell these settings, so code that reads one stops there as soon as a practice has it stored. Look at each line that is new: whoever only asks whether one is entered uses "
				+"ProgramProperties.IsEntered or SecretReadResult.IsEnteredOrNotTold, a setup window a NotShownBox, and whoever makes a call has the server make it. Then correct the line of the file in "
				+"untold-property-readers.tsv.");
		}

		///<summary>A setting of a new database or of the code that the service doesn't tell, and that isn't among the names here, would have readers that nobody has looked at.</summary>
		[TestMethod]
		public void EverySettingThatTheServiceHides_IsAmongTheNames() {
			static bool IsHidden(string name) => !name.EndsWith(" expires",StringComparison.OrdinalIgnoreCase) && _arrayWords.Any(x => name.Contains(x,StringComparison.OrdinalIgnoreCase));
			string sql=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"db","init","new-database.sql"));
			sql=sql.Substring(sql.IndexOf("INSERT INTO `programproperty`",StringComparison.Ordinal));
			const string TEXT="'((?:[^'\\\\]|\\\\.|'')*)'";
			List<string> listNames=Regex.Matches(sql,@"\(\d+,\d+,"+TEXT+","+TEXT+","+TEXT+@",-?\d+,(\d),(\d)\)")
				.Where(x => IsHidden(x.Groups[1].Value) || x.Groups[4].Value=="1" || x.Groups[5].Value=="1").Select(x => x.Groups[1].Value).ToList();
			Assert.IsTrue(listNames.Contains("Key From CallFire"),"The search finds what is there.");
			listNames.AddRange(ReadSources().Values.Where(x => _regexOfSettings.IsMatch(x)).SelectMany(x => _regexNamed.Matches(x)).Select(x => x.Groups[2].Value).Where(IsHidden)
				.Where(x => !x.EndsWith('.') && !x.All(y => char.IsUpper(y) || y=='-')));//messages, and marks of the program's own
			Assert.AreEqual("",string.Join(", ",listNames.Except(_arrayNames).Distinct()),"The OpenPMS API doesn't tell these. Add them to the names, and look at each file that the other test then finds.");
		}

		[TestMethod]
		public void NothingIsOpen() {
			Assert.AreEqual("",string.Join(", ",ReadNamed().Where(x => x[2]=="open").Select(x => x[0])));
		}
	}
}
