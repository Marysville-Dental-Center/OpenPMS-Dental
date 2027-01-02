// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>The Open Dental version an example database comes from.</summary>
	public enum ExampleSource {
		V26_2,
		V25_3_48,
	}

	///<summary>Two databases of each version, since some rules exclude one another: a report that is there and one that isn't, for example.</summary>
	public enum ExampleVariant {
		///<summary>What most practices have.</summary>
		Usual,
		///<summary>The other way through each rule, and values that are easy to get wrong.</summary>
		Rare,
	}

	public enum CaseKind {
		///<summary>The step changes this row.</summary>
		Changed,
		///<summary>The step deletes this row.</summary>
		Deleted,
		///<summary>The step looks at this row, or at one like it, and leaves it as it is.</summary>
		Kept,
		///<summary>The step adds this many rows to the table.</summary>
		Adds,
	}

	public class ConversionCase {
		public string Step="";
		public CaseKind Kind;
		public string Table="";
		///<summary>The row's key. For Adds: how many rows.</summary>
		public long Key;
		public string Text="";
	}

	///<summary>Made-up rows for each step that changes rows, those it changes and those it must leave, each with what is expected of it
	///(docs/specs/move-an-existing-practice.md, 6.3). ConversionExamples runs the program's own steps and holds them to this list. Values are fixed: the same input gives the same rows.</summary>
	public class ConversionCases {
		public const string STEP_REPORTS="2026101971";
		public const string STEP_SCHEMA_25_4="2026102401";
		public const string STEP_NOTE="2026102403";
		public const string STEP_SETTINGS="2026102501";
		public const string STEP_DXC="2026110101";
		public const string STEP_UDS="2026110103";
		public const string STEP_HISTORY="2026110104";
		public const string STEP_MAINTENANCE="2026110206";
		public const string STEP_STOCK="2026110211";
		public const string STEP_TROJAN="2026110781";
		public const string STEP_ORTHO="2026110801";
		public const string STEP_PRESETS="2026112303";
		public const string STEP_NAMES="2026112451";
		///<summary>The moment at which the made-up rows are written, for every column that the server fills in by itself.</summary>
		public const string TIME_OF_ROWS="2026-09-30 18:00:00";
		private readonly Db _db;
		private readonly string _database;
		private readonly ExampleSource _source;
		private readonly ExampleVariant _variant;
		public readonly List<ConversionCase> ListCases=new List<ConversionCase>();

		public ConversionCases(Db db,string database,ExampleSource source,ExampleVariant variant) {
			LocalOnly.EnsureWritableDatabaseName(database);
			_db=db;
			_database=database;
			_source=source;
			_variant=variant;
		}

		private bool IsFromBefore25_4 {
			get { return _source==ExampleSource.V25_3_48; }
		}

		private bool IsUsual {
			get { return _variant==ExampleVariant.Usual; }
		}

		///<summary>Writes the rows. The database has the generator's rows and OfficeFixture's already.</summary>
		public void Write() {
			_db.Use(_database);
			//An old database holds what a strict server refuses (dates of zeros), and the same input has to give the same times.
			string sqlModeWas=Convert.ToString(_db.Scalar("SELECT @@SESSION.sql_mode"));
			_db.Execute("SET SESSION sql_mode='NO_AUTO_VALUE_ON_ZERO',timestamp=UNIX_TIMESTAMP('"+TIME_OF_ROWS+"')");
			try {
				WriteVersions();
				WriteAddresses();
				WriteReports();
				WriteSettings();
				WritePermissions();
				WriteProgramLinks();
				WriteStock();
				WriteInsuranceHistory();
				WritePatients();
				WriteLaterSteps();
				if(!IsFromBefore25_4) {
					WriteNewColumns();
				}
				WriteAwkwardValues();
			}
			finally {
				_db.Execute("SET SESSION timestamp=DEFAULT,sql_mode="+SqlLiteral.Quote(sqlModeWas));
			}
		}

		private void Add(string step,CaseKind kind,string table,long key,string text) {
			ListCases.Add(new ConversionCase { Step=step,Kind=kind,Table=table,Key=key,Text=text });
		}

		///<summary>Adds a row; each value is a SQL literal. Returns its key.</summary>
		private long Insert(string table,string columnKey,params (string Column,string Value)[] arrayValues) {
			long key=_db.ScalarLong("SELECT IFNULL(MAX(`"+columnKey+"`),0)+1 FROM `"+table+"`");
			_db.Execute("INSERT INTO `"+table+"` (`"+columnKey+"`,"+string.Join(",",arrayValues.Select(x => "`"+x.Column+"`"))+") VALUES ("+key.ToString(CultureInfo.InvariantCulture)
				+","+string.Join(",",arrayValues.Select(x => x.Value))+")");
			return key;
		}

		private static string Q(string text) {
			return SqlLiteral.Quote(text);
		}

		private static string N(long number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Sets a preference, with its row if there is none. Returns its PrefNum.</summary>
		private long SetPref(string prefName,string value) {
			long prefNum=_db.ScalarLong("SELECT MIN(PrefNum) FROM preference WHERE PrefName="+Q(prefName));
			if(prefNum==0) {
				return Insert("preference","PrefNum",("PrefName",Q(prefName)),("ValueString",Q(value)),("Comments","''"));
			}
			_db.Execute("UPDATE preference SET ValueString="+Q(value)+" WHERE PrefNum="+N(prefNum));
			return prefNum;
		}

		private void WriteVersions() {
			string version=_source==ExampleSource.V25_3_48 ? "25.3.48.0" : "26.2.0.0";
			string versionProgram=version;
			if(_source==ExampleSource.V26_2 && IsUsual) {
				version="26.2.5.0";
				versionProgram="26.2.9.0";
			}
			if(_source==ExampleSource.V25_3_48 && !IsUsual) {
				version="25.3.47.0";//the other pair that Open Dental's 25.3 leaves
				versionProgram="25.3.54.0";
			}
			Add(StepRecorder.STEP_BEFORE,CaseKind.Changed,"preference",SetPref("DataBaseVersion",version),"the number that keeps Open Dental's programs out");
			Add(StepRecorder.STEP_BEFORE,CaseKind.Changed,"preference",SetPref("ProgramVersion",versionProgram),"the same");
			if(_source==ExampleSource.V26_2) {
				Insert("updatehistory","UpdateHistoryNum",("DateTimeUpdated","'2026-08-14 19:00:00'"),("ProgramVersion",Q(versionProgram)),("Signature","''"));
			}
			//Open Dental's update server: a name that Adoption.Run takes out at its end, or none.
			Add(StepRecorder.STEP_AFTER,IsUsual ? CaseKind.Changed : CaseKind.Kept,"preference",SetPref("WebServiceServerName",IsUsual ? "SYNTH-OLD-SERVER" : ""),
				IsUsual ? "the name of Open Dental's update server is taken out: else no computer could publish" : "no update server was named");
			//On unless somebody turned it off: with it Open Dental's eConnector uploads the database to Open Dental.
			Add(StepRecorder.STEP_BEFORE,IsUsual ? CaseKind.Changed : CaseKind.Kept,"preference",SetPref("SupplementalBackupEnabled",IsUsual ? "1" : "0"),
				IsUsual ? "the upload of the database to Open Dental is turned off" : "that upload is off already");
			if(IsUsual) {
				Add(StepRecorder.STEP_BEFORE,CaseKind.Adds,"securitylog",1,"the Audit Trail says so");
			}
			SetPref("LanguageAndRegion","en-US");
			SetPref("AtoZfolderUsed","1");
			foreach(object[] row in _db.Rows("SELECT DocMiscNum,DocMiscType FROM documentmisc ORDER BY DocMiscNum")) {
				bool isUpdateFile=Convert.ToInt32(row[1])<=1;
				Add(StepRecorder.STEP_BEFORE,isUpdateFile ? CaseKind.Deleted : CaseKind.Kept,"documentmisc",Convert.ToInt64(row[0]),
					isUpdateFile ? "Open Dental's own update files" : "another file");
			}
		}

		///<summary>Settings that hold an address of Open Dental's servers, in every way an address can be written.</summary>
		private void WriteAddresses() {
			//Open Dental's addresses come from the blocked-host list: none is written in this file (NoHqTests).
			IReadOnlyList<string> listDomains=CodeBase.VendorDirect.HqHosts.BlockedDomains;
			string hq=listDomains[0];
			string hqShort=listDomains[1];
			string hqSoft=listDomains[2];
			string hqViewer=listDomains[3];
			string hqCloud=listDomains[4];
			List<(string Name,string Value,bool IsBlanked,string Text)> listPrefs=new List<(string,string,bool,string)> {
				("SyntheticUrlCapitals","https://WWW.OpenDental"+hq.Substring("OpenDental".Length).ToUpperInvariant()+"/Page",true,"capitals"),
				("SyntheticUrlSpaces","  https://www."+hq+":443/x ",true,"blanks around it, and a port"),
				("SyntheticUrlQuery","http://"+hqCloud+"?x=1",true,"no path"),
				("SyntheticUrlUser","https://name:word@api."+hqShort+"/",true,"a name before the host"),
				("SyntheticUrlDot","https://"+hqSoft+"./x",true,"a dot after the host"),
				("SyntheticUrlOther","https://www."+hqViewer+":49998/service.asmx",true,"another of its domains"),
				("SyntheticUrlLonger","https://not"+hq+"/",false,"another domain that ends alike"),
				("SyntheticUrlInside","https://"+hq+".example.com/",false,"another domain that begins alike"),
				("SyntheticUrlPath","https://www.example.com/"+hq,false,"only in the path"),
				("SyntheticUrlFtp","ftp://"+hq+"/file",false,"no web address"),
				("SyntheticUrlNoScheme","www."+hq+"/page",false,"no web address either"),
				("EmailHostingEndpoint","anything",true,"blanked whatever it holds"),
				("MobileSyncServerURL","",false,"blank already"),
			};
			if(!IsUsual) {
				listPrefs.Add(("SyntheticUrlTab","https://www."+hq+"/x\t",true,"a tab after it"));
				listPrefs.Add(("SyntheticUrlLine","https://www."+hq+"/x\r\n",true,"a line break after it"));
				listPrefs.Add(("SyntheticUrlBackslash","https://www."+hq+"\\x",false,"a backslash after the host: .NET reads no address in it"));
				listPrefs.Add(("SyntheticUrlPort","https://www."+hq+":99999/x",false,"a port that there isn't: no address"));
				listPrefs.Add(("SyntheticUrlInner","https://www."+hq+"/a b",false,"a blank in it: a text, no address"));
			}
			foreach((string Name,string Value,bool IsBlanked,string Text) pref in listPrefs) {
				Add(StepRecorder.STEP_BEFORE,pref.IsBlanked ? CaseKind.Changed : CaseKind.Kept,"preference",SetPref(pref.Name,pref.Value),"an address: "+pref.Text);
			}
		}

		private long InsertReport(string internalName,string description,int category,int itemOrder,bool isHidden=false) {
			return Insert("displayreport","DisplayReportNum",("InternalName",Q(internalName)),("ItemOrder",N(itemOrder)),("Description",Q(description)),("Category",N(category)),
				("IsHidden",isHidden ? "1" : "0"),("IsVisibleInSubMenu","0"));
		}

		private void InsertGrant(long userGroupNum,int permType,long fKey=0,string newerDate="0001-01-01",int newerDays=0) {
			Insert("grouppermission","GroupPermNum",("NewerDate",Q(newerDate)),("NewerDays",N(newerDays)),("UserGroupNum",N(userGroupNum)),("PermType",N(permType)),("FKey",N(fKey)));
		}

		private long ReportNum(string internalName) {
			return _db.ScalarLong("SELECT DisplayReportNum FROM displayreport WHERE BINARY InternalName="+Q(internalName));
		}

		///<summary>OfficeFixture has the three reports under Open Dental's own names, each once. The other variant has one that is there already, one that fits
		///twice and one in another group.</summary>
		private void WriteReports() {
			long[] arrayGroups=GroupNums();
			if(IsUsual) {
				foreach((string internalName,string description,int category,string nameFork) report in OfficeFixture.ArrayReportRowsRenamed) {
					Add(STEP_REPORTS,CaseKind.Changed,"displayreport",ReportNum(report.internalName),report.nameFork+": the only row that fits");
				}
				Add(STEP_REPORTS,CaseKind.Kept,"displayreport",ReportNum("ODSyntheticFutureReport"),"a report that the program doesn't have");
				if(IsFromBefore25_4) {
					long sealant=ReportNum("ODDentalSealantMeasure");
					Add(STEP_UDS,CaseKind.Kept,"displayreport",sealant,"the sealant measure, after which UDS+ is added");
					Add(STEP_UDS,CaseKind.Changed,"displayreport",ReportNum("ODRawPopulationData"),"a report after it moves down a place");
					Add(STEP_UDS,CaseKind.Adds,"displayreport",1,"UDS+");
					InsertGrant(arrayGroups[2],OfficeFixture.PermReports,sealant);//a second time: one new row is enough
					InsertGrant(arrayGroups[0],OfficeFixture.PermReports);//every report: needs none
					Add(STEP_UDS,CaseKind.Adds,"grouppermission",1,"the group that may run the sealant measure may run UDS+");
				}
				else {
					Add(STEP_UDS,CaseKind.Changed,"displayreport",InsertReport("ODSyntheticUdsPlus","UDS+ Report for FQHC Dental Services",4,120),"UDS+ under a name of Open Dental's");
				}
				return;
			}
			_db.Execute("UPDATE displayreport SET InternalName='ODProductionByProcedure' WHERE InternalName='ODSyntheticProdByProc'");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",ReportNum("ODProductionByProcedure"),"has the program's name already");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",InsertReport("ODSyntheticProdByProc2","Production by Procedure",1,121),"fits, but the name is taken");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",ReportNum("ODSyntheticInsPendingSupp"),"one of two that fit: none is taken");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",InsertReport("ODSyntheticInsPending2","Ins. Pending Supplementals",3,122),"the other one");
			_db.Execute("UPDATE displayreport SET Category=3 WHERE InternalName='ODSyntheticProcsItemized'");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",ReportNum("ODSyntheticProcsItemized"),"fits, in another group of reports");
			Add(STEP_REPORTS,CaseKind.Changed,"displayreport",InsertReport("odproceduresindividual","  PROCEDURES - individual! ",1,123),"a name that differs by capitals alone isn't the program's");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",InsertReport("ODWebSchedAppointments","Procedures, individual",1,124),"a name that is never taken for another report");
			Add(STEP_REPORTS,CaseKind.Kept,"displayreport",InsertReport("","Procedures individual",1,125),"no name at all");
			long sealantElsewhere=ReportNum("ODDentalSealantMeasure");
			if(IsFromBefore25_4) {
				_db.Execute("UPDATE displayreport SET Category=3,IsHidden=1 WHERE DisplayReportNum="+N(sealantElsewhere));
				Add(STEP_UDS,CaseKind.Adds,"displayreport",1,"UDS+, hidden as the sealant measure is, at the end of Public Health: that one is in another group of reports");
				Add(STEP_UDS,CaseKind.Kept,"displayreport",ReportNum("ODRawPopulationData"),"so none moves");
				Add(STEP_UDS,CaseKind.Adds,"grouppermission",1,"the group that may run the sealant measure may run UDS+");
			}
			else {
				Add(STEP_UDS,CaseKind.Kept,"displayreport",InsertReport("ODSyntheticUds1","UDS+",4,126),"one of two that fit: none is taken");
				Add(STEP_UDS,CaseKind.Kept,"displayreport",InsertReport("ODSyntheticUds2","FQHC UDS plus report",4,127),"the other one");
			}
		}

		private long[] GroupNums() {
			return OfficeFixture.ArrayGroupsFixture.Select(x => _db.ScalarLong("SELECT UserGroupNum FROM usergroup WHERE Description="+Q(x))).ToArray();
		}

		private void WriteSettings() {
			string[] arrayNames={ "IncomeTransfersLimitToPatPayments","RecurringChargesFailEmailEnabled","RecurringChargesFailEmailSubject","RecurringChargesFailEmailBody",
				"UdsPlusDentalLineCodes","RepeatingChargesAllowBackdating","ImagingAllowPdfJavascript","AppointmentMakeRecallSearchesOpenings","BillingEmailType","BillingDefaultServiceDateView" };
			if(IsUsual) {
				Add(STEP_SETTINGS,CaseKind.Kept,"preference",SetPref("BillingEmailType","2"),"one of the ten settings is there, with a value of the practice's");
				Add(STEP_SETTINGS,CaseKind.Kept,"preference",SetPref("RecurringChargesFailEmailSubject",""),"another, blank");
				Add(STEP_SETTINGS,CaseKind.Adds,"preference",8,"the other eight, with their defaults");
			}
			else {
				foreach(string name in arrayNames) {
					Add(STEP_SETTINGS,CaseKind.Kept,"preference",SetPref(name,"3"),"all ten are there");
				}
			}
			if(!IsFromBefore25_4) {
				return;
			}
			object[] rowNote=_db.Rows("SELECT MIN(IF(Note IS NULL,ClaimPaymentNum,NULL)),MIN(IF(Note<>'',ClaimPaymentNum,NULL)) FROM claimpayment")[0];
			Add(STEP_NOTE,CaseKind.Changed,"claimpayment",Convert.ToInt64(rowNote[0]),"a note that is NULL");
			Add(STEP_NOTE,CaseKind.Kept,"claimpayment",Convert.ToInt64(rowNote[1]),"a note");
			_db.Execute("UPDATE insverify SET DateLastAssigned='2026-05-06',SecDateTEdit=SecDateTEdit ORDER BY InsVerifyNum LIMIT 1");
			foreach((string Table,string Key) table in new[] { ("insverify","InsVerifyNum"),("insverifyhist","InsVerifyHistNum") }) {
				foreach(object[] row in _db.Rows("SELECT `"+table.Key+"` FROM `"+table.Table+"` ORDER BY 1")) {
					Add(STEP_SCHEMA_25_4,CaseKind.Changed,table.Table,Convert.ToInt64(row[0]),"the day on which it was assigned becomes that day's midnight");
				}
			}
		}

		private void WritePermissions() {
			long[] arrayGroups=GroupNums();
			//Security Admin (24), Setup (8), Commlog Create and Edit (193, 43), eServices Setup (91), User Query (19): the groups get new permissions for them.
			InsertGrant(arrayGroups[0],24);
			InsertGrant(arrayGroups[0],24,0,"2026-01-15",10);//twice, with other limits: one new row is enough
			InsertGrant(arrayGroups[0],8);
			InsertGrant(arrayGroups[0],91);
			InsertGrant(arrayGroups[0],19);
			InsertGrant(arrayGroups[0],193);
			InsertGrant(arrayGroups[1],193);
			InsertGrant(arrayGroups[1],43,0,"0001-01-01",30);
			InsertGrant(arrayGroups[2],43);
			long groupSetup=Insert("usergroup","UserGroupNum",("Description","'Synthetic Setup'"),("UserGroupNumCEMT","0"));
			InsertGrant(groupSetup,8);
			int countAdmins=1;
			if(!IsUsual) {
				InsertGrant(groupSetup,24);
				countAdmins=2;
			}
			Add(STEP_MAINTENANCE,CaseKind.Adds,"grouppermission",2*countAdmins,"two permissions for each group with Security Admin");
			Add(STEP_PRESETS,CaseKind.Adds,"grouppermission",2,"one for each group with Setup");
			if(!IsFromBefore25_4) {
				//As Open Dental 25.4 left them: Phone Extension is 274, and 272 and 273 are Add and Delete Blockouts.
				_db.Execute("UPDATE grouppermission SET PermType=274 WHERE PermType=272");
				Add(STEP_SETTINGS,CaseKind.Kept,"grouppermission",_db.ScalarLong("SELECT MIN(GroupPermNum) FROM grouppermission WHERE PermType=274"),"Phone Extension has its new number already");
				InsertGrant(arrayGroups[1],272);
				InsertGrant(arrayGroups[2],272,0,"0001-01-01",30);
				InsertGrant(arrayGroups[1],273);
				Add(STEP_SETTINGS,CaseKind.Kept,"grouppermission",_db.ScalarLong("SELECT MIN(GroupPermNum) FROM grouppermission WHERE PermType=272"),"Add Blockouts, which isn't moved a second time");
				return;
			}
			if(IsUsual) {
				Add(STEP_SETTINGS,CaseKind.Changed,"grouppermission",_db.ScalarLong("SELECT MIN(GroupPermNum) FROM grouppermission WHERE PermType=272"),"Phone Extension gets its new number");
				InsertGrant(arrayGroups[0],OfficeFixture.PermBlockouts,0,"2026-01-15");//a date as the limit
				InsertGrant(groupSetup,OfficeFixture.PermBlockouts,0,"0000-00-00");//a date of zeros
				Add(STEP_SETTINGS,CaseKind.Adds,"grouppermission",8,"Add and Delete Blockouts for each of the four groups that could edit them, once, with its limit");
				return;
			}
			_db.Execute("DELETE FROM grouppermission WHERE PermType="+N(OfficeFixture.PermBlockouts));
			InsertGrant(groupSetup,272,0,"2026-01-15",5);
			foreach(object[] row in _db.Rows("SELECT GroupPermNum FROM grouppermission WHERE PermType=272 ORDER BY GroupPermNum")) {
				Add(STEP_SETTINGS,CaseKind.Changed,"grouppermission",Convert.ToInt64(row[0]),"Phone Extension gets its new number; nobody could edit blockouts, so nobody gets more");
			}
		}

		private long InsertProgram(string progName,bool isEnabled,string note="") {
			return Insert("program","ProgramNum",("ProgName",Q(progName)),("ProgDesc",Q("Synthetic link "+progName.Trim())),("Enabled",isEnabled ? "1" : "0"),("Note",Q(note)));
		}

		private long InsertProperty(long programNum,string propertyDesc,string value,long clinicNum=0) {
			return Insert("programproperty","ProgramPropertyNum",("ProgramNum",N(programNum)),("PropertyDesc",Q(propertyDesc)),("PropertyValue",value==null ? "NULL" : Q(value)),("ClinicNum",N(clinicNum)));
		}

		private void WriteProgramLinks() {
			const string ARGUMENTS="Patient arguments";
			const string NAME_OLD="UserName (clear to use OD username)";
			const string NAME_NEW="UserName (clear to use the Open PMS username)";
			const string PODIUM_OLD="Enter 0 to use Open Dental for sending review invitations, or 1 to use the Service";
			long dxc=_db.ScalarLong("SELECT ProgramNum FROM program WHERE ProgName='DXCPatientCreditScore'");
			long trojan=_db.ScalarLong("SELECT ProgramNum FROM program WHERE ProgName='TrojanExpressCollect'");
			long xvWeb=_db.ScalarLong("SELECT ProgramNum FROM program WHERE ProgName='XVWeb'");
			if(IsUsual) {
				Add(STEP_DXC,CaseKind.Changed,"program",dxc,"DXC Patient Credit Score is on: turned off");
				Add(STEP_TROJAN,CaseKind.Kept,"program",trojan,"Trojan Express Collect is off already");
			}
			else {
				//The other way round, one with other capitals and a blank after its name.
				_db.Execute("UPDATE program SET Enabled=0 WHERE ProgramNum="+N(dxc));
				_db.Execute("UPDATE program SET Enabled=1,ProgName='Trojanexpresscollect ' WHERE ProgramNum="+N(trojan));
				Insert("toolbutitem","ToolButItemNum",("ProgramNum",N(trojan)),("ToolBar","7"),("ButtonText","'Second'"));
				Add(STEP_DXC,CaseKind.Kept,"program",dxc,"DXC Patient Credit Score is off already");
				Add(STEP_TROJAN,CaseKind.Changed,"program",trojan,"Trojan Express Collect is on: turned off");
			}
			Add(STEP_DXC,CaseKind.Kept,"program",xvWeb,"another link");
			foreach((string Step,long ProgramNum) link in new[] { (STEP_DXC,dxc),(STEP_TROJAN,trojan) }) {
				foreach(object[] row in _db.Rows("SELECT ToolButItemNum FROM toolbutitem WHERE ProgramNum="+N(link.ProgramNum)+" ORDER BY ToolButItemNum")) {
					Add(link.Step,CaseKind.Deleted,"toolbutitem",Convert.ToInt64(row[0]),"a button of a link whose service has ended");
				}
				Add(link.Step,CaseKind.Kept,"toolbutitem",_db.ScalarLong("SELECT ToolButItemNum FROM toolbutitem WHERE ProgramNum="+N(xvWeb)),"a button of another link");
			}
			long ortho=InsertProgram("OrthoComposite",true,"A note of the practice's own.");
			if(IsUsual) {
				Add(STEP_ORTHO,CaseKind.Changed,"programproperty",InsertProperty(ortho,ARGUMENTS,""),"blank");
			}
			else {
				Add(STEP_ORTHO,CaseKind.Changed,"programproperty",InsertProperty(ortho,ARGUMENTS,null),"NULL is blank too");
				Add(STEP_ORTHO,CaseKind.Changed,"programproperty",InsertProperty(ortho,ARGUMENTS," \t\r\n"),"so are blanks and line breaks");
				Add(STEP_ORTHO,CaseKind.Kept,"programproperty",InsertProperty(ortho,ARGUMENTS,"--id \"[PatNum]\""),"what somebody typed");
			}
			Add(STEP_ORTHO,CaseKind.Kept,"programproperty",InsertProperty(ortho,ARGUMENTS,"",1),"blank, of a clinic");
			Add(STEP_ORTHO,CaseKind.Kept,"programproperty",InsertProperty(ortho,"Synthetic property",""),"another setting of the link");
			Add(STEP_ORTHO,CaseKind.Kept,"programproperty",InsertProperty(xvWeb,ARGUMENTS,""),"the same setting of another link");
			long dentalStudio=InsertProgram(IsUsual ? "DentalStudio" : "dentalstudio",true);
			long podium=InsertProgram("Podium",false);
			Add(STEP_NAMES,CaseKind.Changed,"programproperty",InsertProperty(dentalStudio,NAME_OLD,"synthetic.user"),"a setting with Open Dental's name in its own");
			Add(STEP_NAMES,CaseKind.Changed,"programproperty",InsertProperty(dentalStudio,NAME_OLD,"",1),"the same, of a clinic");
			Add(STEP_NAMES,CaseKind.Changed,"programproperty",InsertProperty(podium,PODIUM_OLD,"1"),"the other one");
			Add(STEP_NAMES,CaseKind.Kept,"programproperty",InsertProperty(xvWeb,NAME_OLD,"x"),"the same name in another link");
			if(!IsUsual) {
				Add(STEP_NAMES,CaseKind.Kept,"programproperty",InsertProperty(dentalStudio,NAME_OLD,"old",2),"the clinic has the new name too");
				Add(STEP_NAMES,CaseKind.Kept,"programproperty",InsertProperty(dentalStudio,NAME_NEW,"new",2),"that one");
				Add(STEP_NAMES,CaseKind.Kept,"programproperty",InsertProperty(podium,PODIUM_OLD.ToUpperInvariant(),"1",3),"other capitals: another name");
			}
		}

		private void WriteStock() {
			//LevelOnHand is a FLOAT, and the ledger begins with it in hundredths.
			string[] arrayLevels={ "0","0.004","0.005","0.006","-0.004","-3","12.5","1e0/3","2.675","16777217","1000000.25" };
			foreach(string level in arrayLevels) {
				Insert("supply","SupplyNum",("SupplierNum","1"),("CatalogNumber","'SYN'"),("Descript",Q("Synthetic supply, on hand "+level)),("Category","1"),("Price","3.455"),("LevelOnHand",level));
			}
			int countRows=(int)_db.ScalarLong("SELECT COUNT(*) FROM supply WHERE ROUND(LevelOnHand,2)<>0");
			Add(STEP_STOCK,CaseKind.Adds,"supplyledger",countRows,"an opening balance for each supply that has something on hand, or less than nothing");
			foreach(object[] row in _db.Rows("SELECT SupplyNum FROM supply ORDER BY SupplyNum")) {
				Add(STEP_STOCK,CaseKind.Kept,"supply",Convert.ToInt64(row[0]),"the supply itself");
			}
		}

		///<summary>OfficeFixture has the ten settings of 25.3 with plain codes.</summary>
		private void WriteInsuranceHistory() {
			if(!IsFromBefore25_4) {
				//26.2 keeps the history in code groups; rows of the old settings that are left mean nothing.
				_db.Execute("UPDATE codegroup SET ShowInHistory=1,HistProcCode='Z1110' WHERE GroupName IN (SELECT GroupName FROM (SELECT GroupName FROM codegroup ORDER BY CodeGroupNum LIMIT 1) g)");
				foreach(object[] row in _db.Rows("SELECT CodeGroupNum FROM codegroup ORDER BY CodeGroupNum")) {
					Add(STEP_HISTORY,CaseKind.Kept,"codegroup",Convert.ToInt64(row[0]),"a code group");
				}
				return;
			}
			if(IsUsual) {
				Add(STEP_HISTORY,CaseKind.Adds,"codegroup",7,"a code group for each kind of history");
			}
			else {
				SetPref("InsHistBWCodes"," Z0272, z0272 ,Z0270-Z0274,Z0273,,Z0277 ");//twice, twice by the range, an empty one
				_db.Execute("UPDATE procedurecode SET ProcCode='z0210' WHERE ProcCode='Z0210'");//codes are compared without regard to capitals, and written as the practice has them
				SetPref("InsHistPanoCodes","Z0998-Z0999,Z0210");
				SetPref("InsHistExamCodes","Z0999,Z0130-Z0199,Z0120");//the first that the practice has is in the range
				SetPref("InsHistProphyCodes","  ");//nothing
				SetPref("InsHistPerioURCodes","");//the next quadrant gives the code
				SetPref("InsHistPerioULCodes","z4341");
				SetPref("InsHistPerioLRCodes","Z4342,Z4341");
				SetPref("InsHistPerioLLCodes","Z4342-4399");//no range: the letter is missing
				SetPref("InsHistPerioMaintCodes","Z4399-Z4342,Z4910-Z49");//a range that holds nothing, and as its digits differ, no range
				_db.Execute("DELETE FROM preference WHERE PrefName='InsHistDebridementCodes'");
				Insert("codegroup","CodeGroupNum",("GroupName","' exam history '"),("ProcCodes","'Z0120'"),("ItemOrder","40"));
				Insert("codegroup","CodeGroupNum",("GroupName","'Exam History 2'"),("ProcCodes","''"),("ItemOrder","7"));
				Add(STEP_HISTORY,CaseKind.Adds,"codegroup",5,"five of the seven kinds have codes, and one name is taken twice");
			}
			foreach(object[] row in _db.Rows("SELECT CodeGroupNum FROM codegroup ORDER BY CodeGroupNum")) {
				Add(STEP_HISTORY,CaseKind.Kept,"codegroup",Convert.ToInt64(row[0]),"a code group that was there");
			}
		}

		///<summary>E-mail addresses: shared only where a chart is exempt (Non-patient, Archived, Deleted), and blank in each status.</summary>
		private void WritePatients() {
			List<long> listPatNums=_db.Rows("SELECT PatNum FROM patient ORDER BY PatNum DESC LIMIT 12").Select(x => Convert.ToInt64(x[0])).ToList();
			for(int i=0;i<listPatNums.Count;i++) {
				string email=i<3 ? "shared@example.com" : i<7 ? "" : i==7 ? "Mixed.Case@Example.com" : i==8 ? "zoë.müller@example.com" : "patient"+N(listPatNums[i])+"@example.com";
				int status=i<3 ? new[] { 1,3,4 }[i] : i<7 ? new[] { 0,2,5,6 }[i-3] : 0;
				_db.Execute("UPDATE patient SET Email="+Q(email)+",PatStatus="+N(status)+" WHERE PatNum="+N(listPatNums[i]));
			}
			_db.Execute("UPDATE patient SET Email='shared@example.com' WHERE PatNum="+N(_db.ScalarLong("SELECT MIN(PatNum) FROM patient")));
			if(!IsUsual) {
				//The column and its key as a patient portal adds them to a practice's own database; the structure check allows exactly these.
				if(_db.ScalarLong("SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='patient' AND COLUMN_NAME='_portal_active_email'")==0) {
					_db.Execute(ConversionExamples.ReadPortalEmailStatement());
				}
			}
		}

		///<summary>Rows for the later steps, which are SQL files and the same ones for everybody.</summary>
		private void WriteLaterSteps() {
			SetPref("AgingBeginDateTime",IsUsual ? "2026-09-30 02:00:00" : "");
			SetPref("TaskAncestorsAllSetInVersion55",IsUsual ? "0" : "1");
			SetPref("TitleBarShowSite","0");
			SetPref("EasyHidePublicHealth",IsUsual ? "0" : "1");
			long siteNum=Insert("site","SiteNum",("Description","'Synthetic School'"),("Note","''"));
			_db.Execute("UPDATE patient SET SiteNum="+N(siteNum)+" ORDER BY PatNum LIMIT 1");
			string clearinghouse=N(_db.ScalarLong("SELECT ClearinghouseNum FROM clearinghouse WHERE Description='Fictional Claims Exchange'"));
			_db.Execute("UPDATE clearinghouse SET HqClearinghouseNum=ClearinghouseNum");
			foreach(string prefName in new[] { "ClearinghouseDefaultDent","ClearinghouseDefaultMed","ClearinghouseDefaultEligibility" }) {
				SetPref(prefName,clearinghouse);
			}
			if(IsUsual) {
				Insert("clinicpref","ClinicPrefNum",("ClinicNum","0"),("PrefName","'PracticeDefaultBillType'"),("ValueString","'1'"));
			}
			else {
				_db.Execute("DELETE FROM clinicpref WHERE ClinicNum=0");
			}
			_db.Execute("DELETE FROM hl7def");//the filler's rows: a practice that exchanges messages with another program can't come
		}

		///<summary>Values in what 25.4 to 26.2 added, in every other row, so that a copy of them proves something.</summary>
		private void WriteNewColumns() {
			SchemaInfo schemaNow=SchemaInfo.Load(_db,_database);
			foreach((string Table,string Column) added in ConversionExamples.ListColumnsSince25_3()) {
				TableInfo table=schemaNow.GetTable(added.Table);
				ColumnInfo column=table?.GetColumn(added.Column);
				if(column==null || added.Table=="codegroup") {
					continue;
				}
				string key="`"+table.PrimaryKey.Name+"`";
				string value=column.IsText ? "CONCAT('Synthetic ',"+key+")" : column.IsDateOnly || column.IsDateTime || column.DataType=="timestamp" ? "'2026-08-01 10:20:30'" : "1+"+key+"%3";
				_db.Execute("UPDATE `"+table.Name+"` SET `"+column.Name+"`="+value+" WHERE "+key+"%2=0");
			}
		}

		///<summary>What a copy gets wrong most easily. No step changes these rows.</summary>
		private void WriteAwkwardValues() {
			long patNum=_db.ScalarLong("SELECT MIN(PatNum) FROM patient");
			_db.Execute("UPDATE patient SET LName='O\\'Example-Łódź',FName='Zoë \"Ζωή\"',FamFinUrgNote='Line 1\\r\\nLine 2\\tand a \\\\ and 100% ; -- no comment' WHERE PatNum="+N(patNum));
			Insert("document","DocNum",("PatNum",N(patNum)),("FileName","'ExampleZoe_Ä 01.JPG'"),("DateCreated","'0000-00-00 00:00:00'"),("Description","'Synthetic picture, capitals in its name'"));
			Insert("securitylog","SecurityLogNum",("PermType","8"),("UserNum","1"),("LogDateTime","'0000-00-00 00:00:00'"),("LogText","NULL"),("PatNum","0"),("CompName","'SYNTHETIC'"));
			//Deleted records at a table's end: their numbers must not be given again.
			foreach((string Table,string Key) table in new[] { ("claim","ClaimNum"),("patient","PatNum"),("securitylog","SecurityLogNum"),("grouppermission","GroupPermNum") }) {
				_db.Execute("ALTER TABLE `"+table.Table+"` AUTO_INCREMENT="+N(_db.ScalarLong("SELECT IFNULL(MAX(`"+table.Key+"`),0)+50 FROM `"+table.Table+"`")));
			}
		}
	}
}
