// The committed db/init/new-database.sql as text, and the procedure code texts of the seed dump it is generated from. No database needed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase.VendorDirect;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;

namespace InitSqlTests {
	[TestClass]
	public class InitSqlFileTests {
		public const string RepoPathFile=@"db\init\new-database.sql";
		public const string RepoPathSeed=@"UnitTests\Resources\dump.txt";
		///<summary>The procedure codes that are not CDT-style codes, with the Open Dental text they keep. A code added here must not carry ADA text.
		///</summary>
		public static readonly Dictionary<string,string> DictOtherCodes=new Dictionary<string,string> {
			{ "~GRP~","Group Note" },
			{ "D8670.auto","Default auto ortho procedure code" },
		};
		///<summary>The tables of the medical code systems, as tools/DevDbTool/InitSqlScrub.cs empties them (INITSQL-COPYRIGHT, owner 2026-11-26:
		///"db/init/new-database.sql shouldn't have any copyright materials").</summary>
		public static readonly string[] ArrayCodeSystemTables={ "cdcrec","cpt","cvx","hcpcs","icd10","icd9","loinc","rxnorm","snomed","sop","ucum" };
		///<summary>Words of the notices that come with licensed third-party content (code sets, vendor material). None may be in a row of the file.
		///</summary>
		public static readonly string[] ArrayThirdPartyNoticeWords={ "Current Dental Terminology","American Dental Association",
			"Current Procedural Terminology","American Medical Association","SNOMED International","IHTSDO","Regenstrief","World Health Organization",
			"All rights reserved","Copyright","©","®","™" };
		private static byte[] _arrayBytes;
		private static string _text;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_arrayBytes=File.ReadAllBytes(ScratchDb.FindRepoFile(RepoPathFile));
			_text=new UTF8Encoding(false,true).GetString(_arrayBytes);
		}

		[TestMethod]
		public void File_IsUtf8WithoutBomAndHasLfLineEnds() {
			Assert.IsFalse(_arrayBytes.Length>=3 && _arrayBytes[0]==0xEF && _arrayBytes[1]==0xBB && _arrayBytes[2]==0xBF,"No byte order mark.");
			Assert.IsFalse(_text.Contains("\r"),"LF line ends only (db/.gitattributes keeps them in every checkout).");
			Assert.IsTrue(_text.EndsWith(";\n"),"The file ends with a complete statement and a line end.");
		}

		[TestMethod]
		public void File_HasTheSeedSessionLines() {
			StringAssert.Contains(_text,"/*!40101 SET NAMES utf8 */;\n");
			StringAssert.Contains(_text,"/*!40101 SET SQL_MODE=''*/;\n");
			StringAssert.Contains(_text,"/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;\n");
			StringAssert.Contains(_text,"/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;\n");
		}

		[TestMethod]
		public void File_CreatesMyIsamTablesAndDropsNothing() {
			List<string> listLines=_text.Split('\n').ToList();
			string[] arrayForbiddenStarts={ "DROP ","TRUNCATE ","DELETE ","UPDATE ","ALTER ","CREATE DATABASE","USE ","GRANT ","CREATE USER" };
			foreach(string line in listLines) {
				foreach(string start in arrayForbiddenStarts) {
					Assert.IsFalse(line.StartsWith(start,StringComparison.OrdinalIgnoreCase),"Only CREATE TABLE and INSERT, no '"+start.Trim()+"': "+line);
				}
			}
			Assert.IsFalse(Regex.IsMatch(_text,@"CREATE TABLE IF NOT EXISTS",RegexOptions.IgnoreCase),
				"Plain CREATE TABLE, so that loading into a database that has tables stops at once.");
			MatchCollection matchesCreate=Regex.Matches(_text,@"^CREATE TABLE `(\w+)` \(\n.*?\n\) (.*?);$",RegexOptions.Multiline|RegexOptions.Singleline);
			Assert.IsTrue(matchesCreate.Count>400,"Every table of the schema: "+matchesCreate.Count);
			Assert.AreEqual(Regex.Matches(_text,"^CREATE TABLE ",RegexOptions.Multiline).Count,matchesCreate.Count);
			foreach(Match match in matchesCreate) {
				StringAssert.StartsWith(match.Groups[2].Value,"ENGINE=MyISAM ","Table "+match.Groups[1].Value);
				Assert.IsFalse(match.Groups[2].Value.Contains("AUTO_INCREMENT="),"No AUTO_INCREMENT counter: "+match.Groups[1].Value);
			}
			List<string> listTables=matchesCreate.Cast<Match>().Select(x => x.Groups[1].Value).ToList();
			CollectionAssert.AreEqual(listTables.OrderBy(x => x,StringComparer.Ordinal).ToList(),listTables,"Tables in name order.");
		}

		[TestMethod]
		public void File_HeaderNamesThisBuildsForkLevelAndSchema() {
			//A fork migration step added without regenerating the file fails here already, in the fast tier.
			string header=_text.Substring(0,_text.IndexOf("*/",StringComparison.Ordinal));
			StringAssert.Contains(header,"at fork schema level "+ForkMigrationHandOff.Runner.LatestLevel+" ",
				"Regenerate the file with tools/New-InitSql.ps1 after a new fork migration step.");
			StringAssert.Contains(header,"(the Open Dental "+SchemaVerifier.ReferenceVersion+" schema");
			StringAssert.Contains(header,"GNU General Public License, version 2");
		}

		[TestMethod]
		public void File_HasNoNameOfThisPcOrTheSeedsPcs() {
			//The PCs of the seed dump's history; the generator removes their rows.
			Assert.AreEqual(-1,_text.IndexOf("JORDANS",StringComparison.OrdinalIgnoreCase),"The file names a PC of the seed dump.");
			//This PC and its user, as the generator checks them: a name that the seed dump also holds (a Windows user called "Admin") proves nothing.
			string seed=File.ReadAllText(ScratchDb.FindRepoFile(RepoPathSeed),new UTF8Encoding(false));
			List<string> listNames=new List<string> { Environment.MachineName,Environment.UserName };
			foreach(string name in listNames.Where(x => !string.IsNullOrEmpty(x) && x.Length>=3)) {
				if(seed.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0) {
					continue;
				}
				Assert.AreEqual(-1,_text.IndexOf(name,StringComparison.OrdinalIgnoreCase),"The file names '"+name+"'.");
			}
			string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if(!string.IsNullOrEmpty(profile)) {
				Assert.AreEqual(-1,_text.IndexOf(profile.Replace("\\","\\\\"),StringComparison.OrdinalIgnoreCase),"The file names "+profile+".");
			}
			//Scratch database names of the generator and of these tests.
			Assert.AreEqual(-1,_text.IndexOf("initsql_",StringComparison.OrdinalIgnoreCase));
			Assert.AreEqual(-1,_text.IndexOf("initsqltest_",StringComparison.OrdinalIgnoreCase));
			Assert.AreEqual(-1,_text.IndexOf("forkmig_",StringComparison.OrdinalIgnoreCase));
		}

		[TestMethod]
		public void File_HasNoOpenDentalHost() {
			foreach(string domain in HqHosts.BlockedDomains) {
				Match match=Regex.Match(_text,@"(?i)(?<![a-z0-9-])(?:[a-z0-9-]+\.)*"+Regex.Escape(domain)+"(?![a-z0-9-])");
				Assert.IsFalse(match.Success,"The file holds the Open Dental host "+match.Value+".");
			}
		}

		///<summary>A new database names this program itself: the title and software name rows hold the product name, not the seed dump's Open
		///Dental defaults (an adopted database keeps those, and the program shows them as the product name).</summary>
		[TestMethod]
		public void File_TitleAndSoftwareNameAreTheProductName() {
			foreach(string prefName in new[] { "MainWindowTitle","SoftwareName" }) {
				Match match=Regex.Match(_text,@"^\('"+prefName+@"','([^']*)',",RegexOptions.Multiline);
				Assert.IsTrue(match.Success,prefName+" row not found.");
				Assert.AreEqual(ProductIdentity.ProductName,match.Groups[1].Value,prefName);
			}
		}

		[TestMethod]
		public void File_ProcedureCodesAreNamedByCodeOnly() {
			List<string[]> listRows=GetProcedureCodeRows(_text,"INSERT INTO `procedurecode` (");
			AssertNeutral(listRows);
		}

		///<summary>INITSQL-COPYRIGHT: no row of a medical code system table (their titles are third-party content: ICD-9-CM, CPT, SNOMED CT, LOINC,
		///RxNorm and the others).</summary>
		[TestMethod]
		public void File_HasNoCodeSystemTitles() {
			foreach(string tableName in ArrayCodeSystemTables) {
				StringAssert.Contains(_text,"\nCREATE TABLE `"+tableName+"` (\n","The table "+tableName+" itself stays.");
				Assert.AreEqual(-1,_text.IndexOf("\nINSERT INTO `"+tableName+"` (",StringComparison.Ordinal),
					"The file holds rows of "+tableName+", code titles of a third-party code system.");
			}
		}

		///<summary>INITSQL-COPYRIGHT: the program link buttons have no picture; the pictures were the vendors' logos.</summary>
		[TestMethod]
		public void File_ProgramLinksHaveNoVendorLogo() {
			List<string[]> listRows=GetRows(_text,"program",new[] { "ProgName","ButtonImage" });
			Assert.IsTrue(listRows.Count>100,"Program link rows: "+listRows.Count);
			foreach(string[] row in listRows) {
				Assert.AreEqual("",row[1]??"","Button picture of the program link "+row[0]+".");
			}
		}

		///<summary>Owner, 2026-11-26 ("make the password blank"): every password property of a program link starts empty.</summary>
		[TestMethod]
		public void File_ProgramLinkPasswordsAreBlank() {
			List<string[]> listRows=GetRows(_text,"programproperty",new[] { "PropertyDesc","PropertyValue" })
				.Where(x => (x[0]??"").IndexOf("password",StringComparison.OrdinalIgnoreCase)>=0).ToList();
			Assert.IsTrue(listRows.Count>=3,"Password properties: "+listRows.Count);
			foreach(string[] row in listRows) {
				Assert.AreEqual("",row[1]??"","Program link property "+row[0]+".");
			}
		}

		///<summary>INITSQL-COPYRIGHT: no row carries the notice words of licensed third-party content. The table definitions are not rows (a column
		///is called ExternalCopyrightNotice).</summary>
		[TestMethod]
		public void File_RowsHaveNoThirdPartyNotice() {
			string rows=string.Join("\n",_text.Split('\n').Where(x => x.StartsWith("INSERT INTO ",StringComparison.Ordinal) || x.StartsWith("(",StringComparison.Ordinal)));
			Assert.IsTrue(rows.Length>500000,"The rows of the file: "+rows.Length);
			foreach(string word in ArrayThirdPartyNoticeWords) {
				int index=rows.IndexOf(word,StringComparison.OrdinalIgnoreCase);
				Assert.AreEqual(-1,index,"'"+word+"' in a row: "+(index<0 ? "" : rows.Substring(Math.Max(0,index-80),Math.Min(200,rows.Length-Math.Max(0,index-80)))));
			}
		}

		[TestMethod]
		public void File_DefaultProcButtonPicturesAre20x20Bitmaps() {
			//UQ-7 of docs/specs/ui-refresh-plan.md (package UI-8): the 8 default procedure buttons with a picture carry new-style pictures in the format
			//procbutton.ButtonImage holds today: a 20x20 bitmap file, 32 bits per pixel, base64 (the Chart module's 20x20 image list).
			Match matchInsert=Regex.Match(_text,@"^INSERT INTO `procbutton` \(`ProcButtonNum`,`Description`,`ItemOrder`,`Category`,`ButtonImage`,`IsMultiVisit`\) VALUES\n(.*?);$",
				RegexOptions.Multiline|RegexOptions.Singleline);
			Assert.IsTrue(matchInsert.Success,"The procbutton rows.");
			List<string> listWithPicture=new List<string>();
			foreach(string line in matchInsert.Groups[1].Value.Split('\n')) {
				Match matchRow=Regex.Match(line,@"^\((\d+),'([^']*)',\d+,\d+,'([A-Za-z0-9+/=]*)',\d+\),?$");
				Assert.IsTrue(matchRow.Success,"A procbutton row: "+line.Substring(0,Math.Min(100,line.Length)));
				if(matchRow.Groups[3].Value=="") {
					continue;
				}
				listWithPicture.Add(matchRow.Groups[2].Value);
				AssertBitmap20x20(Convert.FromBase64String(matchRow.Groups[3].Value),matchRow.Groups[2].Value);
			}
			CollectionAssert.AreEquivalent(new[] { "Amalgam","Composite","Crown-PFM","Crown-Ceramic","RCT","RCT BU PFM","RCT BU Ceramic","PA" },listWithPicture);
		}

		///<summary>Asserts the bytes are a 20x20 bitmap file of 32 bits per pixel, uncompressed, bottom-up, every pixel opaque.</summary>
		public static void AssertBitmap20x20(byte[] arrayBytes,string what) {
			Assert.IsTrue(arrayBytes.Length>=54 && arrayBytes[0]==(byte)'B' && arrayBytes[1]==(byte)'M',what+": a bitmap file.");
			Assert.AreEqual(arrayBytes.Length,BitConverter.ToInt32(arrayBytes,2),what+": the file size.");
			Assert.AreEqual(54,BitConverter.ToInt32(arrayBytes,10),what+": the pixels follow the headers.");
			Assert.AreEqual(40,BitConverter.ToInt32(arrayBytes,14),what+": BITMAPINFOHEADER.");
			Assert.AreEqual(20,BitConverter.ToInt32(arrayBytes,18),what+": 20 pixels wide.");
			Assert.AreEqual(20,BitConverter.ToInt32(arrayBytes,22),what+": 20 pixels high, bottom-up.");
			Assert.AreEqual(32,(int)BitConverter.ToInt16(arrayBytes,28),what+": 32 bits per pixel.");
			Assert.AreEqual(0,BitConverter.ToInt32(arrayBytes,30),what+": uncompressed.");
			Assert.AreEqual(54+20*20*4,arrayBytes.Length,what+": 20x20 pixels and nothing else.");
			for(int i=54+3;i<arrayBytes.Length;i+=4) {
				Assert.AreEqual(255,(int)arrayBytes[i],what+": every pixel opaque.");
			}
		}

		[TestMethod]
		public void Seed_ProcedureCodesAreNamedByCodeOnly() {
			string seed=File.ReadAllText(ScratchDb.FindRepoFile(RepoPathSeed),new UTF8Encoding(false)).Replace("\r\n","\n");
			List<string[]> listRows=GetProcedureCodeRows(seed,"insert  into `procedurecode`(");
			AssertNeutral(listRows);
		}

		///<summary>Code, Descript, AbbrDesc and LaymanTerm of every row of the procedurecode INSERT statements that start with the prefix.</summary>
		private static List<string[]> GetProcedureCodeRows(string text,string insertPrefix) {
			List<string[]> listRows=new List<string[]>();
			string[] arrayLines=text.Split('\n');
			for(int i=0;i<arrayLines.Length;i++) {
				if(!arrayLines[i].StartsWith(insertPrefix,StringComparison.Ordinal)) {
					continue;
				}
				List<string> listColumns=Regex.Matches(arrayLines[i].Substring(0,arrayLines[i].IndexOf(")",StringComparison.Ordinal)),@"`(\w+)`")
					.Cast<Match>().Select(x => x.Groups[1].Value).Skip(1).ToList();
				int indexLayman=listColumns.IndexOf("LaymanTerm");
				Assert.AreEqual("CodeNum,ProcCode,Descript,AbbrDesc",string.Join(",",listColumns.Take(4)));
				Assert.IsTrue(indexLayman>0);
				for(int j=i+1;j<arrayLines.Length;j++) {
					List<string> listValues=SplitValues(arrayLines[j]);
					Assert.AreEqual(listColumns.Count,listValues.Count,"Values of "+arrayLines[j].Substring(0,Math.Min(60,arrayLines[j].Length)));
					listRows.Add(new[] { Unquote(listValues[1]),Unquote(listValues[2]),Unquote(listValues[3]),Unquote(listValues[indexLayman]) });
					if(arrayLines[j].EndsWith(";")) {
						break;
					}
				}
			}
			Assert.IsTrue(listRows.Count>0,"No procedurecode rows found.");
			return listRows;
		}

		///<summary>The values of the named columns of every row of the table's INSERT statements in the file (unquoted; null for NULL).</summary>
		private static List<string[]> GetRows(string text,string tableName,string[] arrayColumns) {
			List<string[]> listRows=new List<string[]>();
			string prefix="INSERT INTO `"+tableName+"` (";
			string[] arrayLines=text.Split('\n');
			for(int i=0;i<arrayLines.Length;i++) {
				if(!arrayLines[i].StartsWith(prefix,StringComparison.Ordinal)) {
					continue;
				}
				List<string> listColumns=Regex.Matches(arrayLines[i].Substring(prefix.Length-1,arrayLines[i].IndexOf(")",StringComparison.Ordinal)-prefix.Length+1),
					@"`(\w+)`").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
				List<int> listIndexes=arrayColumns.Select(x => listColumns.IndexOf(x)).ToList();
				Assert.IsFalse(listIndexes.Contains(-1),"Columns of "+tableName+": "+string.Join(",",listColumns));
				for(int j=i+1;j<arrayLines.Length;j++) {
					List<string> listValues=SplitValues(arrayLines[j]);
					Assert.AreEqual(listColumns.Count,listValues.Count,"Values of "+arrayLines[j].Substring(0,Math.Min(60,arrayLines[j].Length)));
					listRows.Add(listIndexes.Select(x => Unquote(listValues[x])).ToArray());
					if(arrayLines[j].EndsWith(";")) {
						break;
					}
				}
			}
			return listRows;
		}

		private static void AssertNeutral(List<string[]> listRows) {
			int countCdt=0;
			foreach(string[] row in listRows) {
				string code=row[0];
				if(Regex.IsMatch(code,@"^D\d{4}$")) {
					countCdt++;
					Assert.AreEqual("Procedure "+code,row[1],"Descript of "+code);
					Assert.AreEqual(code,row[2],"AbbrDesc of "+code);
					Assert.AreEqual("",row[3]??"","LaymanTerm of "+code);
					continue;
				}
				Assert.IsTrue(DictOtherCodes.ContainsKey(code),"A procedure code that is not CDT-style: "+code+" '"+row[1]+"'. Check that it carries no ADA "
					+"text, then list it in DictOtherCodes.");
				Assert.AreEqual(DictOtherCodes[code],row[1],"Descript of "+code);
			}
			Assert.IsTrue(countCdt>500,"CDT-style codes: "+countCdt);
		}

		///<summary>The values of one row line "(1,'a',NULL),": quotes and backslash escapes respected.</summary>
		private static List<string> SplitValues(string line) {
			string row=line.TrimEnd(',',';');
			Assert.IsTrue(row.StartsWith("(") && row.EndsWith(")"),"A row line: "+line.Substring(0,Math.Min(60,line.Length)));
			row=row.Substring(1,row.Length-2);
			List<string> listValues=new List<string>();
			StringBuilder sb=new StringBuilder();
			bool isInQuote=false;
			for(int i=0;i<row.Length;i++) {
				char c=row[i];
				if(isInQuote) {
					sb.Append(c);
					if(c=='\\' && i+1<row.Length) {
						sb.Append(row[++i]);
					}
					else if(c=='\'') {
						isInQuote=false;
					}
					continue;
				}
				if(c=='\'') {
					isInQuote=true;
					sb.Append(c);
				}
				else if(c==',') {
					listValues.Add(sb.ToString());
					sb.Clear();
				}
				else {
					sb.Append(c);
				}
			}
			listValues.Add(sb.ToString());
			return listValues;
		}

		///<summary>The text of a quoted value; null for NULL.</summary>
		private static string Unquote(string value) {
			if(value=="NULL") {
				return null;
			}
			Assert.IsTrue(value.Length>=2 && value[0]=='\'' && value[value.Length-1]=='\'',"A quoted value: "+value);
			return Regex.Replace(value.Substring(1,value.Length-2),@"\\(.)",x => x.Groups[1].Value=="n" ? "\n" : x.Groups[1].Value=="r" ? "\r"
				: x.Groups[1].Value=="0" ? "\0" : x.Groups[1].Value);
		}
	}
}
