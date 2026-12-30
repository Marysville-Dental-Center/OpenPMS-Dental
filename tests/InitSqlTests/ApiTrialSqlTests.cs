// The SQL of the API trial's start (tools/ApiTrial) in a new database: it runs, needs nothing but the new database, keeps to its own keys, and has the kinds of rows it names. One scratch
// database on the local MariaDB, dropped afterwards; skipped (inconclusive) when it does not answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.UI;

namespace InitSqlTests {
	[TestClass]
	public class ApiTrialSqlTests {
		private const long OLD_KEYS=7000000;
		private const long KEY_OF_NOTHING=7999999;
		private static readonly string _database=ScratchDb.Name("trial");
		private static string? _skipReason;
		private static readonly Dictionary<string,string> _dictKeys=new Dictionary<string,string>();

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			ScratchDb.DropStale();
			ScratchDb.Recreate(_database);
			try {
				ScratchDb.LoadSqlFile(_database,ScratchDb.FindRepoFile(InitSqlFileTests.RepoPathFile));
				ScratchDb.LoadSqlFile(_database,PathOf("practice.sql"));
				ScratchDb.LoadSqlFile(_database,PathOf("old-rows.sql"));
				ScratchDb.LoadSqlFile(_database,PathOf("column-rows.sql"));
			}
			catch(Exception) {
				ScratchDb.DropQuietly(_database);//ClassCleanup does not run then
				throw;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.DropQuietly(_database);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(_database);
			if(_dictKeys.Count==0) {
				foreach(DataRow row in DataCore.GetTable("SELECT TABLE_NAME,COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND COLUMN_KEY='PRI' AND TABLE_NAME<>'openpms_trial_row'").Rows) {
					_dictKeys[row[0].ToString()!]=row[1].ToString()!;
				}
			}
		}

		private static string PathOf(string file) {
			return ScratchDb.FindRepoFile(Path.Combine("tools","ApiTrial",file));
		}

		private static List<(string kind,string table,long key)> GetRows(string where="1=1") {
			return DataCore.GetTable("SELECT Kind,TableName,KeyNum FROM openpms_trial_row WHERE "+where+" ORDER BY Kind,TableName,KeyNum").Rows.Cast<DataRow>()
				.Select(x => (x[0].ToString()!,x[1].ToString()!,Convert.ToInt64(x[2]))).ToList();
		}

		private static DataRow GetRow(string table,long key) {
			return DataCore.GetTable("SELECT * FROM "+table+" WHERE "+_dictKeys[table]+"="+POut.Long(key)).Rows.Cast<DataRow>().Single();
		}

		[TestMethod]
		public void EveryNamedRow_IsThere() {
			List<(string kind,string table,long key)> listRows=GetRows();
			Assert.IsTrue(listRows.Count>400,listRows.Count.ToString());
			List<string> listMissing=listRows.Where(x => DataCore.GetScalar("SELECT COUNT(*) FROM "+x.table+" WHERE "+_dictKeys[x.table]+"="+POut.Long(x.key))!="1").Select(x => x.ToString()).ToList();
			Assert.AreEqual(0,listMissing.Count,string.Join("\r\n",listMissing));
		}

		///<summary>What the names promise, of the kinds that a rule can tell.</summary>
		[TestMethod]
		public void Kinds_AreWhatTheirNamesSay() {
			foreach((string kind,string table,long key) in GetRows("Kind='zero-date'")) {
				List<string> listDates=DataCore.GetTable("SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+table+"' AND DATA_TYPE IN ('date','datetime')").Rows
					.Cast<DataRow>().Select(x => x[0].ToString()!).ToList();
				Assert.AreEqual("1",DataCore.GetScalar("SELECT COUNT(*) FROM "+table+" WHERE "+_dictKeys[table]+"="+POut.Long(key)+" AND ("
					+string.Join(" OR ",listDates.Select(x => x+"='0000-00-00'"))+")"),table);
			}
			foreach((string kind,string table,long key) in GetRows("Kind='null-text'")) {
				Assert.IsTrue(GetRow(table,key).ItemArray.Any(x => x==DBNull.Value),table);
			}
			foreach((string kind,string table,long key) in GetRows("Kind LIKE '%-gone' AND Kind NOT IN ('file-gone')")) {
				Assert.IsTrue(GetRow(table,key).ItemArray.Any(x => x.ToString()!.Contains(KEY_OF_NOTHING.ToString(),StringComparison.Ordinal) || x.ToString()!.Contains("GONE",StringComparison.Ordinal))
					|| table=="patfield",kind+" "+table+" "+key);
			}
			foreach((string kind,string table,long key) in GetRows("Kind='clinic-negative'")) {
				Assert.AreEqual("-1",GetRow(table,key)["ClinicNum"].ToString(),table);
			}
			Assert.AreEqual(DBNull.Value,GetRow("insfilingcode",GetRows("Kind='null-number'").Single().key)["ItemOrder"]);
			Assert.AreEqual("1",DataCore.GetScalar("SELECT Status FROM schedule WHERE ScheduleNum="+GetRows("Kind='old-value' AND TableName='schedule'").Single().key));
		}

		///<summary>column-rows.sql: each date column has a row with a zero date and each text column that may be NULL one with NULL, by name, but in the tables that the file says it leaves out. When this fails
		///after a change of the schema, run tools\ApiTrial\New-ColumnRows.ps1.</summary>
		[TestMethod]
		public void EveryDateAndText_HasARowThatIsOddInIt() {
			List<string> listLeftOut=Regex.Match(File.ReadAllText(PathOf("column-rows.sql")),@"Tables without rows here: ([a-z0-9 ]+)\.").Groups[1].Value.Split(' ').ToList();
			Assert.IsTrue(listLeftOut.Count>40);
			List<(string kind,string table,string column)> listColumns=DataCore.GetTable("SELECT c.DATA_TYPE,c.TABLE_NAME,c.COLUMN_NAME FROM information_schema.COLUMNS c WHERE c.TABLE_SCHEMA=DATABASE() AND c.COLUMN_KEY<>'PRI' "
				+"AND c.EXTRA NOT LIKE '%GENERATED%' AND (c.DATA_TYPE IN ('date','datetime') OR (c.IS_NULLABLE='YES' AND (c.DATA_TYPE LIKE '%char' OR c.DATA_TYPE LIKE '%text')))").Rows.Cast<DataRow>()
				.Select(x => (x[0].ToString()!.StartsWith("date",StringComparison.Ordinal) ? "zero-date-" : "null-text-",x[1].ToString()!,x[2].ToString()!)).Where(x => !listLeftOut.Contains(x.Item2)).ToList();
			List<(string kind,string table,long key)> listRows=GetRows("Kind LIKE 'zero-date-%' OR Kind LIKE 'null-text-%'");
			List<string> listWrong=new List<string>();
			foreach((string kind,string table,string column) in listColumns) {
				List<long> listKeys=listRows.Where(x => x.kind==kind+column && x.table==table).Select(x => x.key).ToList();
				if(listKeys.Count!=1 || DataCore.GetScalar("SELECT COUNT(*) FROM `"+table+"` WHERE `"+_dictKeys[table]+"`="+POut.Long(listKeys[0])+" AND `"+column+"`"+(kind=="zero-date-" ? "='0000-00-00'" : " IS NULL"))!="1") {
					listWrong.Add(table+"."+column);
				}
			}
			Assert.AreEqual("",string.Join(", ",listWrong));
			Assert.AreEqual(listColumns.Count,listRows.Count,"A name of a column that is not there any more.");
		}

		///<summary>The other columns of such a row are as today, so that what an action does with it is about the one.</summary>
		[TestMethod]
		public void TheRowsByColumn_AreOddInOneColumnOnly() {
			List<string> listWrong=new List<string>();
			foreach(IGrouping<string,(string kind,string table,long key)> group in GetRows("KeyNum>=7100000").GroupBy(x => x.table)) {
				List<string> listOdd=DataCore.GetTable("SELECT DATA_TYPE,COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+group.Key+"' AND EXTRA NOT LIKE '%GENERATED%' "
					+"AND (DATA_TYPE IN ('date','datetime') OR (IS_NULLABLE='YES' AND (DATA_TYPE LIKE '%char' OR DATA_TYPE LIKE '%text')))").Rows.Cast<DataRow>()
					.Select(x => x[0].ToString()!.StartsWith("date",StringComparison.Ordinal) ? "COALESCE(`"+x[1]+"`='0000-00-00',0)" : "(`"+x[1]+"` IS NULL)").ToList();
				listWrong.AddRange(DataCore.GetTable("SELECT `"+_dictKeys[group.Key]+"` FROM `"+group.Key+"` WHERE `"+_dictKeys[group.Key]+"` IN ("+string.Join(",",group.Select(x => x.key))+") AND "+string.Join("+",listOdd)+"<>1")
					.Rows.Cast<DataRow>().Select(x => group.Key+" "+x[0]));
			}
			Assert.AreEqual("",string.Join(", ",listWrong));
		}

		///<summary>The number that the rows point at when they point nowhere is in no table, and no row has a key outside this file's range.</summary>
		[TestMethod]
		public void Keys_AreOfTheirOwnRange() {
			Assert.IsTrue(_dictKeys.Count>400);
			foreach(KeyValuePair<string,string> pair in _dictKeys) {
				if(!DataCore.GetScalar("SELECT DATA_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+pair.Key+"' AND COLUMN_NAME='"+pair.Value+"'").Contains("int")) {
					continue;
				}
				Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM `"+pair.Key+"` WHERE `"+pair.Value+"`="+KEY_OF_NOTHING+" OR `"+pair.Value+"`>"+KEY_OF_NOTHING),pair.Key);
			}
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM patient WHERE PatNum<"+OLD_KEYS),"In a new database every patient is one of old-rows.sql.");
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM patient WHERE LName NOT LIKE '%Oldrow%' AND LName NOT LIKE 'YYYY%'"));
		}

		///<summary>As the program checks them, with each kind of line end; the broken one is broken.</summary>
		[TestMethod]
		public void Signatures_AreValid_AndTheBrokenOneIsNot() {
			bool IsValid(string signature,params string[] arrayKeyData) {
				return arrayKeyData.Any(x => {
					using SignatureBox signatureBox=new SignatureBox();
					signatureBox.SetAutoKeyData(x);
					signatureBox.SetSigString(signature);
					return signatureBox.NumberOfTabletPoints()>0;
				});
			}
			bool IsNoteValid(long procNoteNum) {
				DataRow row=GetRow("procnote",procNoteNum);
				string keyData=row["Note"].ToString()+row["UserNum"];
				return IsValid(row["Signature"].ToString()!,keyData.Replace("\r\n","\n"),keyData,keyData.Replace("\r\n","\n").Replace("\n","\r\n"));
			}
			foreach((string kind,string table,long key) in GetRows("TableName='procnote' AND Kind IN ('signature-valid','signature-over-windows-line-ends','signature-typed','signature-second-signer')")) {
				Assert.IsTrue(IsNoteValid(key),kind+" "+key);
			}
			Assert.IsFalse(IsNoteValid(GetRows("Kind='signature-broken'").Single().key));
			foreach((string kind,string table,long key) in GetRows("TableName='treatplan' AND Kind='signature-valid'")) {
				TreatPlan treatPlan=TreatPlans.GetOne(key);
				List<ProcTP> listProcTPs=ProcTPs.RefreshForTP(key).ToList();
				treatPlan.Note=treatPlan.Note.Replace("\r\n","\n");
				Assert.IsTrue(IsValid(treatPlan.Signature,TreatPlans.GetKeyDataForSignatureSaving(treatPlan,listProcTPs)),"treatplan "+key);
			}
			Commlog commlog=Commlogs.GetOne(GetRows("TableName='commlog' AND Kind='signature-valid'").Single().key);
			Assert.IsTrue(IsValid(commlog.Signature,commlog.UserNum+commlog.CommDateTime.ToString("M/d/yyyy h:mm:ss tt",System.Globalization.CultureInfo.InvariantCulture)+commlog.Mode_+commlog.SentOrReceived+commlog.Note));
			List<DataRow> listFields=DataCore.GetTable("SELECT * FROM sheetfield WHERE SheetNum="+GetRows("TableName='sheet' AND Kind='signature-valid'").Single().key+" ORDER BY SheetFieldNum").Rows.Cast<DataRow>().ToList();
			Assert.IsTrue(IsValid(listFields.Single(x => x["FieldType"].ToString()=="9")["FieldValue"].ToString()!.Substring(1),SigBox.GetSignatureKeySheets(listFields)));
		}

		///<summary>The trial's kit signs in by the first five names; the last two are for the reads of the dental school.</summary>
		[TestMethod]
		public void TheTrialsUsers_AreTheseSeven() {
			Assert.AreEqual("trial.admin,trial.frontdesk,trial.nopermission,trial.dayslimit,trial.oneclinic,trial.instructor,trial.student",
				DataCore.GetScalar("SELECT GROUP_CONCAT(UserName ORDER BY UserNum) FROM userod WHERE UserName LIKE 'trial.%' AND IsHidden=0"));
		}

		[TestMethod]
		public void TheTrialsUsers_HaveTheirRights() {
			List<string> GetGrants(string userName,string where="1=1") {
				return DataCore.GetTable("SELECT DISTINCT p.PermType FROM userod u INNER JOIN usergroupattach a ON a.UserNum=u.UserNum INNER JOIN grouppermission p ON p.UserGroupNum=a.UserGroupNum "
					+"WHERE u.UserName='"+userName+"' AND "+where+" ORDER BY p.PermType").Rows.Cast<DataRow>().Select(x => x[0].ToString()!).ToList();
			}
			CollectionAssert.Contains(GetGrants("trial.admin"),((int)EnumPermType.SecurityAdmin).ToString());
			List<string> listFrontDesk=GetGrants("trial.frontdesk");
			Assert.IsTrue(listFrontDesk.Count>50);
			CollectionAssert.DoesNotContain(listFrontDesk,((int)EnumPermType.SecurityAdmin).ToString());
			CollectionAssert.DoesNotContain(listFrontDesk,((int)EnumPermType.Setup).ToString());
			EnumPermType[] arrayModules={ EnumPermType.AppointmentsModule,EnumPermType.FamilyModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.ImagingModule,
				EnumPermType.ManageModule };
			foreach(string userName in new[] { "trial.admin","trial.frontdesk","trial.dayslimit","trial.oneclinic" }) {
				List<string> listGrants=GetGrants(userName);
				Assert.AreEqual("",string.Join(", ",arrayModules.Where(x => !listGrants.Contains(((int)x).ToString()))),userName+" lacks a module: a run as this user would show only refusals.");
			}
			Assert.AreEqual(0,GetGrants("trial.frontdesk","(p.NewerDays<>0 OR p.NewerDate<>'0001-01-01')").Count);
			CollectionAssert.AreEqual(listFrontDesk,GetGrants("trial.oneclinic"));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM usergroupattach a INNER JOIN usergroup g ON g.UserGroupNum=a.UserGroupNum INNER JOIN userod u ON u.UserNum=a.UserNum "
				+"WHERE g.Description='Regular Users' AND u.UserName LIKE 'trial.%'"));
			Assert.AreEqual(0,GetGrants("trial.nopermission").Count);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM userod u INNER JOIN usergroupattach a ON a.UserNum=u.UserNum INNER JOIN forkgrouppermission p ON p.UserGroupNum=a.UserGroupNum "
				+"WHERE u.UserName='trial.nopermission'"));
			CollectionAssert.AreEqual(listFrontDesk,GetGrants("trial.dayslimit"));
			CollectionAssert.AreEqual(listFrontDesk.Where(x => GroupPermissions.PermTakesDates((EnumPermType)int.Parse(x))).ToList(),GetGrants("trial.dayslimit","p.NewerDays=7"));
			Assert.AreEqual("1 HARBOR",DataCore.GetScalar("SELECT CONCAT(u.ClinicIsRestricted,' ',GROUP_CONCAT(c.Abbr)) FROM userod u INNER JOIN userclinic x ON x.UserNum=u.UserNum "
				+"INNER JOIN clinic c ON c.ClinicNum=x.ClinicNum WHERE u.UserName='trial.oneclinic'"));
			//This database has no made-up practice, so nobody is an instructor or a student here: New-TrialStart.ps1 stops when one of the two has no provider.
			CollectionAssert.AreEqual(GetGrants("trial.instructor","p.PermType<>"+(int)EnumPermType.AdminDentalInstructors),GetGrants("trial.student"));
			CollectionAssert.Contains(GetGrants("trial.instructor"),((int)EnumPermType.AdminDentalInstructors).ToString());
			CollectionAssert.Contains(GetGrants("trial.student"),((int)EnumPermType.ManageModule).ToString());
			CollectionAssert.DoesNotContain(GetGrants("trial.student"),((int)EnumPermType.AccountModule).ToString());
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM userod WHERE Password<>''"),"No password, not even a made-up one.");
		}

		///<summary>One whole grant for each type there is, so that no action of the trial is refused for a permission that a new database does not give its administrators. A type that was added since
		///belongs in practice.sql.</summary>
		[TestMethod]
		public void TrialAdmin_HasEveryPermission() {
			List<(EnumPermType permType,string grant)> listGrants=new List<(EnumPermType,string)>();
			foreach(string table in new[] { "grouppermission","forkgrouppermission" }) {
				listGrants.AddRange(DataCore.GetTable("SELECT p.PermType,CONCAT(p.NewerDate,' ',p.NewerDays,' ',p.FKey) FROM userod u INNER JOIN usergroupattach a ON a.UserNum=u.UserNum "
					+"INNER JOIN "+table+" p ON p.UserGroupNum=a.UserGroupNum WHERE u.UserName='trial.admin'").Rows.Cast<DataRow>().Select(x => ((EnumPermType)Convert.ToInt32(x[0]),x[1].ToString()!)));
			}
			List<EnumPermType> listExpected=Enum.GetValues<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny).ToList();
			Assert.AreEqual("",string.Join(", ",listExpected.Where(x => listGrants.Count(y => y.permType==x)!=1).Select(x => (int)x+" "+x)),"Not there once.");
			Assert.AreEqual("",string.Join(", ",listGrants.Where(x => !listExpected.Contains(x.permType)).Select(x => x.permType)),"Not a permission to give.");
			Assert.AreEqual("0001-01-01 0 0",string.Join(", ",listGrants.Select(x => x.grant).Distinct()));
			//The kit adds a missing type to this group, which must change no other user's rights.
			Assert.AreEqual("trial.admin",DataCore.GetScalar("SELECT GROUP_CONCAT(COALESCE(u.UserName,a.UserNum)) FROM usergroupattach a LEFT JOIN userod u ON u.UserNum=a.UserNum "
				+"WHERE a.UserGroupNum IN (SELECT x.UserGroupNum FROM usergroupattach x INNER JOIN userod y ON y.UserNum=x.UserNum WHERE y.UserName='trial.admin')"));
		}

		private static string GetOutside(string hl7Folder) {
			string sql=File.ReadAllText(PathOf("outside-connections.sql"),new UTF8Encoding(false)).Replace("\r\n","\n").TrimEnd().TrimEnd(';');
			return string.Join("\n",DataCore.GetTable("SET @trial_hl7='"+POut.String(hl7Folder)+"';"+sql).Rows.Cast<DataRow>().Select(x => x[0].ToString()));
		}

		///<summary>New-TrialStart.ps1 writes no dump when the query names something.</summary>
		[TestMethod]
		public void OutsideConnections_AreOff_AndEachThatIsOnIsNamed() {
			Assert.AreEqual("",GetOutside(""));
			(string on,string off,string name)[] arraySwitches={
				("UPDATE program SET Enabled=1 WHERE ProgName='Xcharge'","UPDATE program SET Enabled=0","program link: Xcharge"),
				("UPDATE clearinghouse SET LoginID='x' WHERE ClearinghouseNum=1","UPDATE clearinghouse SET LoginID=''","clearinghouse 1"),
				("INSERT INTO emailaddress (EmailAddressNum,SMTPserver,EmailUsername,EmailPassword,SenderAddress,Pop3ServerIncoming,AccessToken,RefreshToken,QueryString) VALUES (5,'smtp.example.com','','','','','','','')",
					"DELETE FROM emailaddress","e-mail account 5"),
				("UPDATE clinic SET SmsContractDate='2020-01-01' WHERE ClinicNum=6000001","UPDATE clinic SET SmsContractDate='0001-01-01'","texting of clinic 6000001"),
				("UPDATE preference SET ValueString='1' WHERE PrefName='EConnectorEnabled'","UPDATE preference SET ValueString='0' WHERE PrefName='EConnectorEnabled'","setting: EConnectorEnabled"),
			};
			foreach((string on,string off,string name) in arraySwitches) {
				DataCore.NonQ(on);
				Assert.AreEqual(name,GetOutside(""));
				DataCore.NonQ(off);
			}
			DataCore.NonQ("INSERT INTO hl7def (HL7DefNum,Description,IncomingFolder,OutgoingFolder,IncomingPort,OutgoingIpPort,FieldSeparator,ComponentSeparator,SubcomponentSeparator,RepetitionSeparator,EscapeCharacter,"
				+"InternalType,InternalTypeVersion,IsEnabled,Note,HL7Server,HL7ServiceName,SftpUsername,SftpPassword,SftpInSocket) VALUES (5,'x','C:\\\\trial\\\\hl7\\\\in','C:\\\\trial\\\\hl7\\\\out','','','','','','','','','',1,'','','','','','')");
			Assert.AreEqual("HL7 interface 5",GetOutside(""));
			Assert.AreEqual("",GetOutside(@"C:\trial\hl7\"));
			Assert.AreEqual("HL7 interface 5",GetOutside(@"C:\other\hl7\"));
			DataCore.NonQ("DELETE FROM hl7def");
		}

		///<summary>The marks belong to the trial's dump alone: no new database and no fork step may have them.</summary>
		[TestMethod]
		public void TheTrialsTables_AreInNoOtherDatabase() {
			Assert.IsFalse(File.ReadAllText(ScratchDb.FindRepoFile(InitSqlFileTests.RepoPathFile)).Contains("openpms_trial",StringComparison.OrdinalIgnoreCase));
			string folderSteps=Path.GetDirectoryName(ScratchDb.FindRepoFile(Path.Combine("OpenPmsDentalBusiness","Misc","ForkMigrations","README.md")))!;
			Assert.IsFalse(Directory.EnumerateFiles(folderSteps,"*",SearchOption.AllDirectories).Any(x => File.ReadAllText(x).Contains("openpms_trial",StringComparison.OrdinalIgnoreCase)));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='openpms_trial_start'"),"Only New-TrialStart.ps1 writes the mark.");
		}

		[TestMethod]
		public void TheData_IsMadeUp() {
			foreach(string file in new[] { "practice.sql","old-rows.sql","column-rows.sql" }) {
				string text=File.ReadAllText(PathOf(file),new UTF8Encoding(false,true));
				List<string> listPhones=Regex.Matches(text,@"\(?206\)?[ .-]*(\d{3})[ .-]*(\d{2})\d{2}").Cast<Match>().Where(x => x.Groups[1].Value!="555" || x.Groups[2].Value!="01").Select(x => x.Value).ToList();
				Assert.AreEqual(0,listPhones.Count,string.Join(", ",listPhones));
				List<string> listDomains=Regex.Matches(text,@"[A-Za-z0-9_.]+@([A-Za-z0-9-]+\.[A-Za-z.]+)").Cast<Match>().Select(x => x.Groups[1].Value).Distinct().ToList();
				Assert.AreEqual(0,listDomains.Count(x => x!="example.com"),string.Join(", ",listDomains));
			}
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM patient WHERE SSN<>''"));
		}
	}
}
