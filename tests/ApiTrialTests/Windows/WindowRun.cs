// The complete run (docs/specs/complete-run.md), as the test starts it: one process after the other until every window was tried or the time is up, and the table that says how each one did.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MySqlConnector;
using OpenPmsDentalBusiness;
using TestProbeHost;

namespace ApiTrialTests.Windows {
	public sealed class WindowRun {
		///<summary>A file with an operation in each line, and behind a tab a word about it for the table: those that the service of the run does not have yet.</summary>
		public const string VARIABLE_UNSERVED="OPMS_API_TRIAL_UNSERVED";
		///<summary>The number of a made-up patient of the start, instead of the one that is found.</summary>
		public const string VARIABLE_PATIENT="OPMS_API_TRIAL_PATIENT";
		///<summary>The path of .NET's tool dotnet-stack: a window that does not answer is then written down with where its thread stands.</summary>
		public const string VARIABLE_STACK="OPMS_API_TRIAL_STACK";
		private const string VARIABLE_WATCH="OPMS_NO_DATABASE";
		///<summary>Nothing listens there: what the program sends to the outside ends on this computer.</summary>
		private const string PROXY_NOWHERE="http://127.0.0.1:9";
		private const string PASSWORD="Trial-Windows-1";
		///<summary>So often a new process may end without having got any further.</summary>
		private const int MAX_NO_PROGRESS=3;
		private readonly TrialDatabaseAddress _trialDatabaseAddress;
		private readonly string _pathSettings;
		private readonly string _folder;
		private readonly string _folderWatch;
		private readonly DateTime _dateTimeLimit;
		public string Words="";
		///<summary>WindowCrawlOrder.IsWithoutDatabase. Whatever still asks the database is refused, and stands in the table.</summary>
		public bool IsWithoutDatabase;
		private const string VARIABLE_WATCH_STOP="OPMS_NO_DATABASE_STOP";
		///<summary>A file with the names of windows, one in each line: these are opened directly, and nothing else (DirectOpen).</summary>
		public const string VARIABLE_DIRECT="OPMS_API_TRIAL_DIRECT";
		public string UserName=TrialUser.Administrator;
		///<summary>"" when everything was tried; else why the run ended before.</summary>
		public string Ended { get; private set; }="";
		public List<WindowRow> Rows { get; private set; }=new List<WindowRow>();

		///<param name="pathSettings">The kit's settings file; "" for the program with its database alone.</param>
		///<param name="folder">With the journal of a run before, this one goes on after it.</param>
		public WindowRun(TrialDatabaseAddress trialDatabaseAddress,string pathSettings,string folder,DateTime dateTimeLimit) {
			_trialDatabaseAddress=trialDatabaseAddress;
			_pathSettings=pathSettings;
			_folder=folder;
			_folderWatch=Path.Combine(folder,"windows-database");
			_dateTimeLimit=dateTimeLimit;
		}

		///<summary>The starts of the program that are measured.</summary>
		private const int STARTS=5;
		///<summary>So often the clicks go on in a new process after one that ended.</summary>
		private const int MAX_CLICK_PROCESSES=4;

		///<summary>The clicks that staff do most (ClickRun) instead of every window, and the program's start.</summary>
		public ClickTable RunClicks() {
			//The copy of the lists that a computer keeps (ReferenceDataStore.ForThisComputer): made by the first start here, used by the others, and taken away.
			string folderLists=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),CodeBase.ProgramNames.LocalAppDataFolderName,"Lists");
			string[] GetFiles() => Directory.Exists(folderLists) ? Directory.GetFiles(folderLists) : Array.Empty<string>();
			string[] arrayFilesBefore=GetFiles();
			try {
				return RunClicksKeepingLists();
			}
			finally {
				foreach(string path in GetFiles().Except(arrayFilesBefore)) {
					File.Delete(path);
				}
			}
		}

		private ClickTable RunClicksKeepingLists() {
			WindowCrawlOrder windowCrawlOrder=Prepare();
			windowCrawlOrder.Clicks=ClickRows.Find(_trialDatabaseAddress,windowCrawlOrder.PatNum,UserName);
			string answer="";
			for(int i=0;i<MAX_CLICK_PROCESSES && answer!=WindowCrawlHost.ANSWER_DONE && answer!=WindowCrawlHost.ANSWER_TIME;i++) {
				answer=RunProcess(windowCrawlOrder);
			}
			Ended=answer==WindowCrawlHost.ANSWER_DONE ? "" : answer==WindowCrawlHost.ANSWER_TIME ? "the time was up" : answer;
			windowCrawlOrder.IsStartOnly=true;
			for(int i=0;i<STARTS && ClickRun.Read(_folder).Count(x => x.Click==ClickRun.CLICK_START)<STARTS && DateTime.Now<_dateTimeLimit;i++) {
				RunProcess(windowCrawlOrder);
			}
			return new ClickTable(ClickCounted.ReadFile(RepoFile.Find("tests","ApiTrialTests","Windows","clicks.tsv")),ClickRun.Read(_folder),Ended);
		}

		private WindowCrawlOrder Prepare() {
			Directory.CreateDirectory(_folder);
			File.Delete(Path.Combine(_folder,CrawlJournal.FILE_STOP));
			TrialGuard.CheckDatabase(_trialDatabaseAddress);
			PrepareDatabase();
			WindowCrawlOrder windowCrawlOrder=new WindowCrawlOrder { Database=IsWithoutDatabase ? new TrialDatabaseAddress { Port=0 } : _trialDatabaseAddress,PathSettings=_pathSettings,UserName=UserName,Password=PASSWORD,IsWithoutDatabase=IsWithoutDatabase,PatNum=FindPatient(),
				PathNotPressed=RepoFile.Find("tests","ApiTrialTests","Windows","notpressed.tsv"),
				PathEveryRow=RepoFile.Find("tests","ApiTrialTests","Windows","everyrow.tsv"),
				PathTyped=RepoFile.Find("tests","ApiTrialTests","Windows","typed.tsv"),PathEverySave=RepoFile.Find("tests","ApiTrialTests","Windows","everysave.tsv"),Folder=_folder,Words=Words,Limit=_dateTimeLimit };
			GiveRows(windowCrawlOrder.PatNum);
			(windowCrawlOrder.AptNum,windowCrawlOrder.AptDate,windowCrawlOrder.ApptViewNum)=FindAppointment(windowCrawlOrder.PatNum);
			string pathDirect=Environment.GetEnvironmentVariable(VARIABLE_DIRECT)??"";
			if(pathDirect!="") {
				windowCrawlOrder.Direct=DirectOpen.Read(_trialDatabaseAddress,pathDirect,windowCrawlOrder.PatNum);
			}
			return windowCrawlOrder;
		}

		public void Run() {
			WindowCrawlOrder windowCrawlOrder=Prepare();
			Dictionary<string,HashSet<string>> dictStoredBefore=ReadStored();
			using SomebodyElse? somebodyElse=Words.Contains(SomebodyElse.WORD,StringComparison.Ordinal) || Words.Contains(WindowCrawl.PAYMENTS,StringComparison.Ordinal) ? new SomebodyElse(_trialDatabaseAddress,_folder) : null;
			int countNoProgress=0;
			while(true) {
				int countBefore=new CrawlJournal(_folder).Lines.Count(x => x.Kind!=CrawlLineKind.Process);
				string answer=RunProcess(windowCrawlOrder);
				if(answer==WindowCrawlHost.ANSWER_DONE) {
					break;
				}
				CrawlJournal crawlJournal=new CrawlJournal(_folder);
				if(answer==WindowCrawlHost.ANSWER_TIME || DateTime.Now>_dateTimeLimit || crawlJournal.IsStopped) {
					Ended=crawlJournal.IsStopped ? "it was stopped" : "the time was up";
					break;
				}
				CrawlLine? crawlLineLost=crawlJournal.GetLost();
				countNoProgress=crawlJournal.Lines.Count(x => x.Kind!=CrawlLineKind.Process)==countBefore ? countNoProgress+1 : 0;
				crawlJournal.Add(new CrawlLine { Kind=CrawlLineKind.Lost,Window=crawlLineLost?.Window??"",Key=crawlLineLost?.Key??"",Why=answer,Way=crawlLineLost?.Way??new List<CrawlStep>() });
				if(countNoProgress>=MAX_NO_PROGRESS) {
					Ended=answer;
					break;
				}
			}
			WriteStored(dictStoredBefore);
			MakeRows();
		}

		///<summary>Money, appointments and prescriptions: what a Save sent is held against what the kit's own database has afterwards, where the window cannot be opened again.</summary>
		private static readonly string[] _arrayStored=new[] { "payment","paysplit","claimpayment","claimproc","adjustment","payplan","payplancharge","installmentplan","creditcard","repeatcharge","appointment","schedule","scheduleop",
			"reqstudent","patplan","treatplan","labcase","clockevent","timeadjust","rxpat","refattach","procedurelog","etrans","etrans835attach","deposit","discountplan","feesched","histappointment" };

		///<summary>The rows of these tables as text; the time of the last change is left out.</summary>
		private Dictionary<string,HashSet<string>> ReadStored() {
			Dictionary<string,HashSet<string>> dictStored=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
			using MySqlConnection mySqlConnection=_trialDatabaseAddress.Open();
			foreach(string table in _arrayStored) {
				HashSet<string> hashSetRows=new HashSet<string>(StringComparer.Ordinal);
				//Each column as text: a day of zeros is no date for the connector.
				List<string> listColumns=new List<string>();
				using(MySqlCommand mySqlCommandColumns=new MySqlCommand("SELECT COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=@table ORDER BY ORDINAL_POSITION",mySqlConnection)) {
					mySqlCommandColumns.Parameters.AddWithValue("@table",table);
					using MySqlDataReader mySqlDataReaderColumns=mySqlCommandColumns.ExecuteReader();
					while(mySqlDataReaderColumns.Read()) {
						listColumns.Add(mySqlDataReaderColumns.GetString(0));
					}
				}
				using MySqlCommand mySqlCommand=new MySqlCommand("SELECT "+string.Join(",",listColumns.Select(x => "CAST(`"+x+"` AS CHAR) AS `"+x+"`"))+" FROM `"+table+"`",mySqlConnection);
				using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
				while(mySqlDataReader.Read()) {
					List<string> listFields=new List<string>();
					for(int i=0;i<mySqlDataReader.FieldCount;i++) {
						string name=mySqlDataReader.GetName(i);
						if(name=="DateTStamp" || name=="SecDateTEdit" || mySqlDataReader.IsDBNull(i)) {
							continue;
						}
						string value=Convert.ToString(mySqlDataReader.GetValue(i),CultureInfo.InvariantCulture)??"";
						if(value!="" && value!="0" && !value.StartsWith("0001-01-01",StringComparison.Ordinal) && !value.StartsWith("0000-00-00",StringComparison.Ordinal)) {
							listFields.Add(name+"="+Regex.Replace(value,@"\s+"," "));
						}
					}
					hashSetRows.Add(string.Join("; ",listFields));
				}
				dictStored[table]=hashSetRows;
			}
			return dictStored;
		}

		///<summary>Windows-stored.tsv: each row that this run made, changed (what was and what is) or took away. All of it is made up.</summary>
		private void WriteStored(Dictionary<string,HashSet<string>> dictStoredBefore) {
			List<string> listLines=new List<string>();
			foreach((string table,HashSet<string> hashSetRows) in ReadStored()) {
				Dictionary<string,string> dictBefore=dictStoredBefore[table].GroupBy(x => x.Split(';')[0]).ToDictionary(x => x.Key,x => x.First());//by its key, the first column
				foreach(string row in hashSetRows.Where(x => !dictStoredBefore[table].Contains(x))) {
					if(!dictBefore.TryGetValue(row.Split(';')[0],out string? rowBefore)) {
						listLines.Add(table+"\tnew\t"+row);
						continue;
					}
					List<string> listBefore=rowBefore.Split("; ").ToList();
					List<string> listNow=row.Split("; ").ToList();
					listLines.Add(table+"\tchanged\t"+listNow[0]+"\twas: "+string.Join("; ",listBefore.Except(listNow))+"\tis: "+string.Join("; ",listNow.Except(listBefore)));
				}
				HashSet<string> hashSetKeys=hashSetRows.Select(x => x.Split(';')[0]).ToHashSet(StringComparer.Ordinal);
				listLines.AddRange(dictBefore.Where(x => !hashSetKeys.Contains(x.Key)).Select(x => table+"\tgone\t"+x.Value));
			}
			File.AppendAllLines(Path.Combine(_folder,"Windows-stored.tsv"),listLines,new UTF8Encoding(false));
		}

		private string RunProcess(WindowCrawlOrder windowCrawlOrder) {
			Dictionary<string,string?> dictBefore=new Dictionary<string,string?>();
			void Set(string name,string value) {
				dictBefore[name]=Environment.GetEnvironmentVariable(name);
				Environment.SetEnvironmentVariable(name,value);
			}
			ProbeProcess? probeProcess=null;
			try {
				Set("HTTP_PROXY",PROXY_NOWHERE);
				Set("HTTPS_PROXY",PROXY_NOWHERE);
				Set("ALL_PROXY",PROXY_NOWHERE);
				Set("NO_PROXY","localhost,127.0.0.1,::1");
				string pathWatch=Path.Combine(RepoFile.Find("tools","NoDatabaseWatch"),"bin","Debug","NoDatabaseWatch.dll");
				if(_pathSettings!="" && !File.Exists(pathWatch)) {
					throw new InvalidOperationException("Build tools/NoDatabaseWatch first: "+pathWatch+" is not there.");
				}
				if(File.Exists(pathWatch)) {
					Set(ProbeProcess.VARIABLE_STARTUP_HOOKS,pathWatch);
					Set(VARIABLE_WATCH,_folderWatch);
					Set(VARIABLE_WATCH_STOP,IsWithoutDatabase ? "1" : "");
				}
				TimeSpan timeSpan=_dateTimeLimit-DateTime.Now+TimeSpan.FromMinutes(10);
				probeProcess=ProbeProcess.Start(Path.GetDirectoryName(typeof(WindowCrawlHost).Assembly.Location)!,null,typeof(WindowCrawlHost),timeSpan);
				string problem=probeProcess.Call(WindowCrawlHost.START,JsonSerializer.Serialize(windowCrawlOrder));
				string answer=problem!="" ? "the program did not start: "+problem : probeProcess.Call(WindowCrawlHost.RUN);
				return answer==WindowCrawlHost.ANSWER_DONE || answer==WindowCrawlHost.ANSWER_TIME ? answer : answer+DescribeStack(probeProcess.ProcessId);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the process ended, by its own exit or by a fault
				string output=probeProcess?.ErrorOutput??"";
				return "the process ended: "+ex.Message.Split('\n')[0].Trim()+(output=="" ? "" : " | "+output.Substring(Math.Max(0,output.Length-2000)));
			}
			finally {
				probeProcess?.Dispose();
				foreach(KeyValuePair<string,string?> pair in dictBefore) {
					Environment.SetEnvironmentVariable(pair.Key,pair.Value);
				}
			}
		}

		///<summary>Where the window's thread stands, from the inside out, the program's own methods only. "" without the tool.</summary>
		private static string DescribeStack(int processId) {
			string pathTool=Environment.GetEnvironmentVariable(VARIABLE_STACK)??"";
			if(pathTool=="") {
				return "";
			}
			using Process process=Process.Start(new ProcessStartInfo(pathTool,"report -p "+processId.ToString(CultureInfo.InvariantCulture)) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true })!;
			string output=process.StandardOutput.ReadToEnd();
			process.WaitForExit();
			string thread=Regex.Split(output,@"^Thread \(",RegexOptions.Multiline).FirstOrDefault(x => x.Contains("ProgramDriver.RunUi",StringComparison.Ordinal))??"";
			return string.Concat(thread.Split('\n').Select(x => x.Trim()).Where(x => x.Contains('!') && !x.StartsWith("System.",StringComparison.Ordinal) && !x.StartsWith("?",StringComparison.Ordinal))
				.Take(12).Select(x => " < "+Regex.Replace(x.Substring(x.IndexOf('!')+1),@"\(.*","")));
		}

		#region What it needs in the database
		///<summary>The start's users have none, and the program lets nobody in without. The kit's next reset takes it away.</summary>
		private void PrepareDatabase() {
			using MySqlConnection mySqlConnection=_trialDatabaseAddress.Open();
			//The monthly question about backups would stand before the main window.
			using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE userod SET Password=@password WHERE UserName=@name;"
				+"UPDATE preference SET ValueString=DATE_FORMAT(CURDATE(),'%Y-%m-%d') WHERE PrefName='BackupReminderLastDateRun';"
				//Setup > Show Features: everything, so that its menus and buttons are there.
				+"UPDATE preference SET ValueString='0' WHERE PrefName IN('EasyHideCapitation','EasyHideMedicaid','EasyHidePublicHealth','EasyHideDentalSchools','EasyHideHospitals','EasyHideInsurance',"
				+"'EasyHideClinical','EasyHideRepeatCharges','EasyBasicModules');"
				+"UPDATE preference SET ValueString='1' WHERE PrefName IN('ShowFeatureEhr','ShowFeatureMedicalInsurance','ShowFeatureSuperfamilies','ShowFeaturePatientClone','ShowFeatureEnterprise',"
				+"'ShowFeatureReactivations','ShowFeeSchedGroups','EraShowControlIdFilter','OrthoEnabled');"
				//Its tables are not in the schema: every window of it stops there.
				+"UPDATE preference SET ValueString='0' WHERE PrefName='ChildDaycare'",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@password",Authentication.GenerateLoginDetails(PASSWORD,HashTypes.SHA3_512).ToString());
			mySqlCommand.Parameters.AddWithValue("@name",UserName);
			mySqlCommand.ExecuteNonQuery();
			if(!IsWithoutDatabase) {
				return;
			}
			using MySqlCommand mySqlCommandAccount=new MySqlCommand("UPDATE userod SET DomainUser=@account WHERE UserName=@name;UPDATE preference SET ValueString='1' WHERE PrefName='DomainLoginEnabled';"
				+"UPDATE preference SET ValueString=@path WHERE PrefName='DomainLoginPath';UPDATE preference SET ValueString=@guid WHERE PrefName='DomainObjectGuid'",mySqlConnection);
			mySqlCommandAccount.Parameters.AddWithValue("@account",DomainLogin.BuildDomainUser(NoDirectory.GUID,NoDirectory.ACCOUNT));
			mySqlCommandAccount.Parameters.AddWithValue("@name",UserName);
			mySqlCommandAccount.Parameters.AddWithValue("@path","LDAP://"+NoDirectory.DISTINGUISHED_NAME);
			mySqlCommandAccount.Parameters.AddWithValue("@guid",NoDirectory.GUID);
			mySqlCommandAccount.ExecuteNonQuery();
		}

		///<summary>The made-up patient who has the most kinds of records, so that most grids have a row to open. Nobody with a pop-up in the family: it would stand before the main
		///window.</summary>
		private long FindPatient() {
			if(long.TryParse(Environment.GetEnvironmentVariable(VARIABLE_PATIENT),NumberStyles.None,CultureInfo.InvariantCulture,out long patNum)) {
				return patNum;
			}
			string[] arrayTables=new[] { "appointment","claim","payment","payplan","treatplan","document","commlog","recall","rxpat","disease","medicationpat","allergy","adjustment","patplan","labcase","sheet",
				"refattach","statement" };
			using MySqlConnection mySqlConnection=_trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT PatNum FROM patient WHERE PatStatus=0 AND NOT EXISTS(SELECT 1 FROM popup INNER JOIN patient member ON member.PatNum=popup.PatNum "
				+"WHERE member.Guarantor=patient.Guarantor) ORDER BY "+string.Join("+",arrayTables.Select(x => "EXISTS(SELECT 1 FROM `"+x+"` WHERE `"+x
				+"`.PatNum=patient.PatNum)"))+" DESC,PatNum LIMIT 1",mySqlConnection);
			return Convert.ToInt64(mySqlCommand.ExecuteScalar()??throw new InvalidOperationException("The start has no patient."),CultureInfo.InvariantCulture);
		}

		///<summary>The start has each kind of record with another made-up patient. Two of each kind that the patient has none of become theirs, so that its windows can be opened. Only kinds whose rows need no
		///other row of the patient.</summary>
		private void GiveRows(long patNum) {
			using MySqlConnection mySqlConnection=_trialDatabaseAddress.Open();
			foreach(string table in new[] { "perioexam","medlab","orthochartrow","vaccinepat","ehrcareplan","patfield","labcase","repeatcharge","mount","allergy","disease","commlog","rxpat","installmentplan","orthohardware" }) {
				using MySqlCommand mySqlCommandCount=new MySqlCommand("SELECT COUNT(*) FROM `"+table+"` WHERE PatNum=@patNum",mySqlConnection);
				mySqlCommandCount.Parameters.AddWithValue("@patNum",patNum);
				if(Convert.ToInt64(mySqlCommandCount.ExecuteScalar(),CultureInfo.InvariantCulture)>0) {
					continue;
				}
				using MySqlCommand mySqlCommand=new MySqlCommand("UPDATE `"+table+"` SET PatNum=@patNum WHERE PatNum<>0 LIMIT 2",mySqlConnection);
				mySqlCommand.Parameters.AddWithValue("@patNum",patNum);
				mySqlCommand.ExecuteNonQuery();
			}
			//A clone is a link between two patients.
			using MySqlCommand mySqlCommandClone=new MySqlCommand("UPDATE patientlink SET PatNumFrom=@patNum WHERE LinkType=@clone AND PatNumTo<>@patNum LIMIT 1",mySqlConnection);
			mySqlCommandClone.Parameters.AddWithValue("@patNum",patNum);
			mySqlCommandClone.Parameters.AddWithValue("@clone",(int)PatientLinkType.Clone);
			mySqlCommandClone.ExecuteNonQuery();
			GiveCodes(mySqlConnection);
			using(MySqlCommand mySqlCommandOrtho=new MySqlCommand("UPDATE patplan SET OrthoAutoFeeBilledOverride=50 WHERE PatNum=@patNum;"
				+"UPDATE insplan INNER JOIN inssub USING(PlanNum) INNER JOIN patplan USING(InsSubNum) SET insplan.OrthoType="+(int)OrthoClaimType.InitialPlusPeriodic+" WHERE patplan.PatNum=@patNum",mySqlConnection)) {//a fee of the patient's own can be typed over
				mySqlCommandOrtho.Parameters.AddWithValue("@patNum",patNum);
				mySqlCommandOrtho.ExecuteNonQuery();
			}
			GiveEraWithTwoPayments(mySqlConnection);
		}

		///<summary>An ERA whose message has two payments, for the window that asks which one: made of one that the kit has, with its payment a second time under numbers of its own. All ERAs are of today, so that the lists show them.</summary>
		private static void GiveEraWithTwoPayments(MySqlConnection mySqlConnection) {
			using(MySqlCommand mySqlCommandToday=new MySqlCommand("UPDATE etrans SET DateTimeTrans=NOW() WHERE Etype=@type",mySqlConnection)) {
				mySqlCommandToday.Parameters.AddWithValue("@type",(int)EtransType.ERA_835);
				mySqlCommandToday.ExecuteNonQuery();
			}
			long etransNum=0;
			string text="";
			using(MySqlCommand mySqlCommandFind=new MySqlCommand("SELECT EtransNum,MessageText FROM etrans INNER JOIN etransmessagetext USING(EtransMessageTextNum) WHERE Etype=@type ORDER BY EtransNum",mySqlConnection)) {
				mySqlCommandFind.Parameters.AddWithValue("@type",(int)EtransType.ERA_835);
				using MySqlDataReader mySqlDataReader=mySqlCommandFind.ExecuteReader();
				while(mySqlDataReader.Read()) {
					string message=mySqlDataReader.GetString(1);
					if(Regex.Matches(message,@"\bST\*835\*").Count>1) {
						return;
					}
					if(etransNum==0 && Regex.IsMatch(message,REGEX_PAYMENT,RegexOptions.Singleline)) {
						etransNum=mySqlDataReader.GetInt64(0);
						text=message;
					}
				}
			}
			if(etransNum==0) {
				return;
			}
			Match match=Regex.Match(text,REGEX_PAYMENT,RegexOptions.Singleline);
			string second=Regex.Replace(match.Value,@"\b(ST\*835\*|SE\*\d+\*)"+Regex.Escape(match.Groups[1].Value),x => x.Groups[1].Value+"0099");
			second=Regex.Replace(second,@"\bTRN\*1\*([^*~]+)",x => "TRN*1*"+x.Groups[1].Value+"B");
			text=Regex.Replace(text.Insert(match.Index+match.Length,second),@"\bGE\*1\*","GE*2*");
			using MySqlCommand mySqlCommandText=new MySqlCommand("INSERT INTO etransmessagetext (MessageText) VALUES (@text)",mySqlConnection);
			mySqlCommandText.Parameters.AddWithValue("@text",text);
			mySqlCommandText.ExecuteNonQuery();
			using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO etrans (DateTimeTrans,ClearingHouseNum,Etype,ClaimNum,OfficeSequenceNumber,CarrierTransCounter,CarrierTransCounter2,CarrierNum,CarrierNum2,PatNum,BatchNumber,AckCode,TransSetNum,Note,"
				+"EtransMessageTextNum,AckEtransNum,PlanNum,InsSubNum,TranSetId835,CarrierNameRaw,PatientNameRaw,UserNum) SELECT NOW(),ClearingHouseNum,Etype,ClaimNum,OfficeSequenceNumber,CarrierTransCounter,CarrierTransCounter2,CarrierNum,CarrierNum2,"
				+"PatNum,BatchNumber,AckCode,TransSetNum,'Trial: two payments',@textNum,AckEtransNum,PlanNum,InsSubNum,'',CarrierNameRaw,PatientNameRaw,UserNum FROM etrans WHERE EtransNum=@num",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@textNum",mySqlCommandText.LastInsertedId);
			mySqlCommand.Parameters.AddWithValue("@num",etransNum);
			mySqlCommand.ExecuteNonQuery();
		}

		///<summary>One payment of an ERA, with its number.</summary>
		private const string REGEX_PAYMENT=@"ST\*835\*(\w+)[*~].*?\bSE\*\d+\*\1~\s*";

		///<summary>A few made-up codes for each list of codes that is empty, so that what needs one can be saved. None is of a published list, nor are the words.</summary>
		private static void GiveCodes(MySqlConnection mySqlConnection) {
			foreach((string table,string columns,string values) in new[] {
				("snomed","SnomedCode,Description","'99000000@n','Trial finding @n'"),
				("icd9","ICD9Code,Description","'T9@n.0','Trial illness, older code @n'"),
				("icd10","Icd10Code,Description,IsCode","'Z9T.@n','Trial illness @n','1'"),
				("loinc","LoincCode,Component,PropertyObserved,TimeAspct,SystemMeasured,ScaleType,MethodType,StatusOfCode,NameShort,ClassType,UnitsRequired,OrderObs,HL7FieldSubfieldID,ExternalCopyrightNotice,"
					+"NameLongCommon,UnitsUCUM,RankCommonTests,RankCommonOrders","'9900@n-0','Trial substance @n','','','','','','ACTIVE','Trial test @n','',0,'Both','','','Trial test of substance @n','',0,0"),
				("rxnorm","RxCui,MmslCode,Description","'9900000@n','','Trialamine @n mg Oral Tablet'"),
				("cpt","CptCode,Description,VersionIDs","'T900@n','Trial service @n',''"),
				("hcpcs","HcpcsCode,DescriptionShort","'T99@n0','Trial supply @n'"),
				("cvx","CvxCode,Description,IsActive","'99@n','Trial vaccine @n','1'"),
				("sop","SopCode,Description","'99@n','Trial payer @n'"),
			}) {
				using MySqlCommand mySqlCommandCount=new MySqlCommand("SELECT COUNT(*) FROM `"+table+"`",mySqlConnection);
				if(Convert.ToInt64(mySqlCommandCount.ExecuteScalar(),CultureInfo.InvariantCulture)>0) {
					continue;
				}
				using MySqlCommand mySqlCommand=new MySqlCommand("INSERT INTO `"+table+"` ("+columns+") VALUES "+string.Join(",",Enumerable.Range(1,4).Select(x => "("+values.Replace("@n",x.ToString(CultureInfo.InvariantCulture))+")")),mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
		}

		///<summary>Of the patient, else of anybody. Their latest one in the schedule.</summary>
		private (long aptNum,DateTime aptDate,long apptViewNum) FindAppointment(long patNum) {
			using MySqlConnection mySqlConnection=_trialDatabaseAddress.Open();
			using MySqlCommand mySqlCommand=new MySqlCommand("SELECT AptNum,DATE(AptDateTime),apptview.ApptViewNum FROM appointment "
				+"INNER JOIN operatory ON operatory.OperatoryNum=appointment.Op AND operatory.IsHidden=0 INNER JOIN apptviewitem ON apptviewitem.OpNum=appointment.Op "
				+"INNER JOIN apptview ON apptview.ApptViewNum=apptviewitem.ApptViewNum AND apptview.ClinicNum=0 AND apptview.OnlyScheduledProvs=0 WHERE AptStatus IN(1,2) AND AptDateTime>'1900-01-01' "
				+"ORDER BY PatNum=@patNum DESC,AptDateTime DESC LIMIT 1",mySqlConnection);
			mySqlCommand.Parameters.AddWithValue("@patNum",patNum);
			using MySqlDataReader mySqlDataReader=mySqlCommand.ExecuteReader();
			return mySqlDataReader.Read() ? (mySqlDataReader.GetInt64(0),mySqlDataReader.GetDateTime(1),mySqlDataReader.GetInt64(2)) : (0,DateTime.MinValue,0);
		}
		#endregion What it needs in the database

		#region The table
		///<summary>Every window of the program, whether it was reached or not.</summary>
		public static List<string> GetWindowNames() {
			Assembly assemblyProgram=typeof(OpenPmsDental.FormOpenDental).Assembly;
			return assemblyProgram.GetTypes().Concat(typeof(WpfControls.UI.Button).Assembly.GetTypes()).Where(x => !x.IsAbstract && !x.IsGenericType
				&& (typeof(System.Windows.Forms.Form).IsAssignableFrom(x) || typeof(OpenPmsDental.FrmODBase).IsAssignableFrom(x)) && x.Name!="FormODBase" && x.Name!="FormFrame" && x.Name!="FrmODBase")
				.Select(x => x.Name).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		///<summary>What the specification has for "not as things are now": the window says why, and that is right. They stand in the list of presses.</summary>
		private static readonly string[] _arrayRefusals=new[] { "409","412","422" };
		private static readonly Regex _regexStatus=new Regex(@"^(?:[A-Z]+ )?(\S+) (\d{3})(?: |$)",RegexOptions.CultureInvariant);

		private void MakeRows() {
			CrawlJournal crawlJournal=new CrawlJournal(_folder);
			Dictionary<string,string> dictUnserved=new Dictionary<string,string>(StringComparer.Ordinal);
			string pathUnserved=Environment.GetEnvironmentVariable(VARIABLE_UNSERVED)??"";
			if(pathUnserved!="") {
				foreach(string[] arrayFields in File.ReadAllLines(pathUnserved).Where(x => x!="").Select(x => x.Split('\t'))) {
					dictUnserved[arrayFields[0]]=arrayFields.Length>1 ? arrayFields[1] : "not served";
				}
			}
			List<string> GetErrors(CrawlLine crawlLine) => crawlLine.Exceptions.Concat(crawlLine.Requests.Where(x => {
				Match match=_regexStatus.Match(x);
				return !match.Success || int.Parse(match.Groups[2].Value,CultureInfo.InvariantCulture)>=400 && !_arrayRefusals.Contains(match.Groups[2].Value)
					&& !x.Contains("\"file_missing\"",StringComparison.Ordinal);//the made-up rows name files that nobody made
			}).Select(x => (_regexStatus.Match(x) is Match match && match.Success && dictUnserved.TryGetValue(match.Groups[1].Value,out string? word) ? "["+word+"] " : "")+x)).ToList();
			ILookup<string,string[]> lookupDatabase=(Directory.Exists(_folderWatch) ? Directory.GetFiles(_folderWatch,"*.tsv") : Array.Empty<string>()).SelectMany(File.ReadAllLines)
				.Select(x => x.Split('\t')).Where(x => x.Length>3 && (x[0]=="Window" || x[0]=="Thread")).ToLookup(x => x[1].Split('.')[0]);
			List<CrawlLine> listPresses=crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.PressEnds).ToList();
			List<CrawlLine> listLost=crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.Lost).ToList();
			foreach(string name in GetWindowNames()) {
				List<CrawlLine> listOpenings=listPresses.Where(x => x.Opened==name).ToList();
				List<CrawlLine> listInside=listPresses.Where(x => x.Window==name).ToList();
				WindowRow windowRow=new WindowRow { Name=name,CountOpened=listOpenings.Count,CountPressed=listInside.Count,CountNotPressed=crawlJournal.Lines.Count(x => x.Kind==CrawlLineKind.NotPressed
					&& x.Window==name) };
				Rows.Add(windowRow);
				if(listOpenings.Count>0) {
					windowRow.From=listOpenings[0].Window+" "+listOpenings[0].Key;
					windowRow.MsShown=listOpenings.Min(x => x.MsShown);
					windowRow.MsQuiet=listOpenings.Min(x => x.MsQuiet);
					windowRow.CountRequests=listOpenings.Max(x => x.Requests.Count);
				}
				windowRow.ErrorsOpening=listOpenings.SelectMany(GetErrors).Distinct().ToList();
				windowRow.Messages=listOpenings.SelectMany(x => x.Messages).Concat(crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.Closes && x.Window==name)
					.Select(x => "when it closes"+(x.Why=="" ? "" : " ("+x.Why+")")+": "+string.Join(" / ",x.Messages))).Distinct().ToList();
				windowRow.ErrorsInside=listInside.SelectMany(x => GetErrors(x).Select(y => x.Key+": "+y)).Concat(listLost.Where(x => x.Window==name).Select(x => x.Key+": "+x.Why))
					.Concat(crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.Closes && x.Window==name).SelectMany(x => x.Exceptions).Select(x => "when it closes: "+x)).Distinct().ToList();
				windowRow.SaveKept=string.Join("; ",crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.SaveChecked && x.Window==name).Select(x => x.Key+": "+x.Why));
				CrawlLine? crawlLineSave=listInside.Where(x => x.IsSave).OrderByDescending(x => x.IsClosed).FirstOrDefault();
				windowRow.Saved=crawlLineSave==null ? "" : GetErrors(crawlLineSave).Count>0 ? "error" : crawlLineSave.IsClosed ? "saved" : crawlLineSave.Messages.Count>0 ? "says: "+crawlLineSave.Messages[0]
					: "stays open";
				windowRow.Database=lookupDatabase[name].Select(x => x[2]+" ("+x[3]+")").Concat(crawlJournal.Lines.Where(x => x.Kind==CrawlLineKind.Process ? name==WindowCrawl.MAIN
					: x.Kind==CrawlLineKind.Closes ? name==x.Window : x.Kind==CrawlLineKind.PressEnds && (x.Opened=="" ? x.Window : x.Opened)==name).SelectMany(x => x.Database)).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			}
		}

		///<summary>Windows.tsv has the table, Windows-presses.tsv each press, Windows-routed.txt the numbers. Returns the path of the first.</summary>
		public string Write() {
			string Field(object value) => Regex.Replace(Convert.ToString(value,CultureInfo.InvariantCulture)??"",@"[\t\r\n]+"," ");
			string path=Path.Combine(_folder,"Windows.tsv");
			StringBuilder stringBuilder=new StringBuilder("Verdict\tWindow\tms shown\tms filled\tRequests\tOpened\tSaved\tText after Save\tPressed\tNot pressed\tErrors opening\tSays\tErrors of presses\tAsks the database\tFrom\r\n");
			foreach(WindowRow windowRow in Rows.OrderBy(x => x.Verdict).ThenBy(x => x.Name,StringComparer.Ordinal)) {
				stringBuilder.Append(string.Join("\t",new object[] { windowRow.VerdictText,windowRow.Name,windowRow.MsShown,windowRow.MsQuiet,windowRow.CountRequests,windowRow.CountOpened,windowRow.Saved,windowRow.SaveKept,
					windowRow.CountPressed,windowRow.CountNotPressed,string.Join(" || ",windowRow.ErrorsOpening),string.Join(" || ",windowRow.Messages),string.Join(" || ",windowRow.ErrorsInside),
					string.Join("; ",windowRow.Database),windowRow.From }.Select(Field))+"\r\n");
			}
			File.WriteAllText(path,stringBuilder.ToString(),new UTF8Encoding(true));
			stringBuilder=new StringBuilder("Window\tPressed\tOpened\tms shown\tms filled\tRequests\tClosed\tSays\tExceptions\tEach request\r\n");
			foreach(CrawlLine crawlLine in new CrawlJournal(_folder).Lines.Where(x => x.Kind==CrawlLineKind.PressEnds || x.Kind==CrawlLineKind.Lost || x.Kind==CrawlLineKind.NotPressed || x.Kind==CrawlLineKind.Closes)) {
				stringBuilder.Append(string.Join("\t",new object[] { crawlLine.Window,crawlLine.Key,crawlLine.Kind==CrawlLineKind.PressEnds ? crawlLine.Opened+(crawlLine.Why=="" ? "" : " ("+crawlLine.Why+")") : crawlLine.Kind+": "+crawlLine.Why,
					crawlLine.MsShown,crawlLine.MsQuiet,crawlLine.Requests.Count,crawlLine.IsClosed ? "1" : "",string.Join(" || ",crawlLine.Messages),string.Join(" || ",crawlLine.Exceptions),
					string.Join(" || ",crawlLine.Requests) }.Select(Field))+"\r\n");
			}
			File.WriteAllText(Path.Combine(_folder,"Windows-presses.tsv"),stringBuilder.ToString(),new UTF8Encoding(true));
			File.WriteAllText(Path.Combine(_folder,"Windows-routed"+(UserName==TrialUser.Administrator ? "" : "-"+UserName)+".txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"\r\n"+this+"\r\n");
			return path;
		}

		///<summary>The windows that still said they were loading when they were judged: what they hold was not seen.</summary>
		public List<string> NotLoaded => Rows.Where(x => x.ErrorsOpening.Concat(x.ErrorsInside).Any(y => y.Contains(CrawlJournal.NOT_LOADED,StringComparison.Ordinal))).Select(x => x.Name).OrderBy(x => x,StringComparer.Ordinal).ToList();
		///<summary>More of them, and it is the run that is wrong: nothing of it counts.</summary>
		private const int MAX_NOT_LOADED=5;

		public bool IsGood => Ended=="" && Words=="" && NotLoaded.Count<=MAX_NOT_LOADED && Rows.All(x => x.Verdict==WindowVerdict.Works);

		public override string ToString() {
			return "API trial, Windows: "+string.Join(", ",Rows.GroupBy(x => x.Verdict).OrderBy(x => x.Key).Select(x => x.Count().ToString(CultureInfo.InvariantCulture)+" "+x.First().VerdictText))
				+(Ended=="" ? "" : "; ended before the end: "+Ended)+(NotLoaded.Count==0 ? "" : "; still loading when judged: "+string.Join(", ",NotLoaded))
				+(NotLoaded.Count<=MAX_NOT_LOADED ? "" : "; so many that THIS RUN PROVES NOTHING")+": "+(IsGood ? "GOOD" : "NOT GOOD");
		}
		#endregion The table
	}

	///<summary>The worst first.</summary>
	public enum WindowVerdict {
		Error,
		AsksDatabase,
		Says,
		Works,
		NotReached,
	}

	public sealed class WindowRow {
		public string Name="";
		public string From="";
		public int CountOpened;
		public int MsShown;
		public int MsQuiet;
		public int CountRequests;
		public int CountPressed;
		public int CountNotPressed;
		public string Saved="";
		///<summary>What was changed before the Save, and whether the window shows it when it is opened again.</summary>
		public string SaveKept="";
		public List<string> ErrorsOpening=new List<string>();
		public List<string> ErrorsInside=new List<string>();
		public List<string> Messages=new List<string>();
		public List<string> Database=new List<string>();

		public WindowVerdict Verdict => ErrorsOpening.Count>0 || ErrorsInside.Count>0 ? WindowVerdict.Error : CountOpened==0 && CountPressed==0 ? WindowVerdict.NotReached
			: Database.Count>0 ? WindowVerdict.AsksDatabase : Messages.Count>0 ? WindowVerdict.Says : WindowVerdict.Works;

		public string VerdictText => Verdict switch {
			WindowVerdict.Error => "error",
			WindowVerdict.AsksDatabase => "still asks the database",
			WindowVerdict.Says => "says something",
			WindowVerdict.Works => "works",
			_ => "not reached",
		};
	}
}
