// The scratch database of a measurement: db/init/new-database.sql in a new database perf_<time>_<process>, filled with a practice of a
// realistic size (synthetic: made-up names, 555-01xx phones), and its image folder with generated pictures in the temp folder. Dispose drops
// both. What a killed run left (older than two hours) is dropped by the next one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DataConnectionBase;
using MySqlConnector;

namespace PerfTests {
	public sealed class PerfDb:IDisposable {
		public const string PREFIX="perf_";
		public const string PASSWORD="Synthetic-1";
		public const int COUNT_PATIENTS=5000;
		public const int COUNT_OPS=8;
		///<summary>Appointments a day in the three years, and in the four weeks around today.</summary>
		private const int APPTS_USUAL=26;
		private const int APPTS_FULL=80;
		///<summary>Two adults with an ordinary history, each guarantor of a family of three.</summary>
		public const long PATNUM_USUAL_A=10;
		public const long PATNUM_USUAL_B=40;
		///<summary>A long history: 150 more procedures, 60 notes, 40 payments.</summary>
		public const long PATNUM_LONG=100;
		///<summary>A mount of 18 X-rays, 40 other pictures and a 24 megapixel photo.</summary>
		public const long PATNUM_IMAGES=202;
		///<summary>A mount of 4 bitewings and a panoramic picture.</summary>
		public const long PATNUM_FEW_IMAGES=205;
		public const long MOUNTNUM_18=1;
		public const long MOUNTNUM_4=2;
		public const long DOCNUM_PHOTO_LARGE=59;
		public const long DOCNUM_PANO=60;
		public readonly string Name;
		public readonly string AtoZFolder;
		private static string FolderBase {
			get { return Path.Combine(Path.GetTempPath(),"opms-perf"); }
		}

		public PerfDb() {
			Name=PREFIX+DateTime.Now.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture)+"_"+Environment.ProcessId;
			AtoZFolder=Path.Combine(FolderBase,Name);
			using(MySqlConnection connection=Open("")) {
				DropLeftovers(connection);
				Exec(connection,"CREATE DATABASE `"+Name+"` CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci");
			}
			try {
				using(MySqlConnection connection=Open(Name)) {
					//As the program's server: missing values take the type's default. This session only.
					Exec(connection,"SET SESSION sql_mode=''");
					foreach(string command in Regex.Split(File.ReadAllText(Path.Combine(PerfEnv.Root,"db","init","new-database.sql")),";\\r?\\n")) {
						if(Regex.Replace(command,"/\\*[^!].*?\\*/|^--.*$","",RegexOptions.Singleline|RegexOptions.Multiline).Trim()!="") {
							Exec(connection,command);
						}
					}
					Exec(connection,"SET SESSION sql_mode=''");
					SetUp(connection);
					Fill(connection);
				}
				PerfPictures.Write(this);
			}
			catch(Exception) {
				Dispose();
				throw;
			}
		}

		public void Dispose() {
			using(MySqlConnection connection=Open("")) {
				Exec(connection,"DROP DATABASE IF EXISTS `"+Name+"`");
			}
			if(Directory.Exists(AtoZFolder)) {
				Directory.Delete(AtoZFolder,true);
			}
			DeleteFolderBase();
		}

		///<summary>The folder over the runs' own ones, when no run is using it.</summary>
		internal static void DeleteFolderBase() {
			if(Directory.Exists(FolderBase) && !Directory.EnumerateFileSystemEntries(FolderBase).Any()) {
				Directory.Delete(FolderBase);
			}
		}

		private static void DropLeftovers(MySqlConnection connection) {
			List<string> listNames=new List<string>();
			using(MySqlCommand command=new MySqlCommand("SHOW DATABASES LIKE 'perf\\_%'",connection))
			using(MySqlDataReader reader=command.ExecuteReader()) {
				while(reader.Read()) {
					listNames.Add(reader.GetString(0));
				}
			}
			foreach(string name in listNames) {
				Match match=Regex.Match(name,"^perf_(\\d{14})_\\d+$");
				if(!match.Success || DateTime.Now-DateTime.ParseExact(match.Groups[1].Value,"yyyyMMddHHmmss",CultureInfo.InvariantCulture)<TimeSpan.FromHours(2)) {
					continue;
				}
				Exec(connection,"DROP DATABASE IF EXISTS `"+name+"`");
				if(Directory.Exists(Path.Combine(FolderBase,name))) {
					Directory.Delete(Path.Combine(FolderBase,name),true);
				}
			}
		}

		///<summary>A connection to the local test server; database "" for none.</summary>
		public static MySqlConnection Open(string database,int port=3306,string options="") {
			if(database!="" && !database.StartsWith(PREFIX,StringComparison.Ordinal)) {
				throw new ArgumentException("Only databases whose name starts with "+PREFIX+" are opened.");
			}
			string text="Server=127.0.0.1;Port="+port.ToString(CultureInfo.InvariantCulture)+";User ID=root;Password=;Connection Timeout=15;Default Command Timeout=600;"
				+"Allow User Variables=true;"+(database=="" ? "" : "Database="+database+";")+options;
			MySqlConnection connection=new MySqlConnection(DevDbTls.Apply(text+(port==3306 ? "" : "SslMode=None;")));
			connection.Open();
			return connection;
		}

		public static void Exec(MySqlConnection connection,string text) {
			using MySqlCommand command=new MySqlCommand(text,connection);
			command.ExecuteNonQuery();
		}

		public long Scalar(string text) {
			using MySqlConnection connection=Open(Name);
			using MySqlCommand command=new MySqlCommand(text,connection);
			return Convert.ToInt64(command.ExecuteScalar(),CultureInfo.InvariantCulture);
		}

		private void SetUp(MySqlConnection connection) {
			using(MySqlCommand command=new MySqlCommand("UPDATE preference SET ValueString=@path WHERE PrefName='DocPath'",connection)) {
				command.Parameters.AddWithValue("@path",AtoZFolder+"\\");
				command.ExecuteNonQuery();
			}
			Exec(connection,"UPDATE preference SET ValueString=DATE_FORMAT(CURDATE(),'%Y-%m-%d') WHERE PrefName='BackupReminderLastDateRun'");
			Exec(connection,"UPDATE preference SET ValueString='SAMPLE-PC' WHERE PrefName='WebServiceServerName'");//another computer: a Release build asks at its start to publish itself otherwise, and waits
			Exec(connection,"UPDATE preference SET ValueString=SUBSTRING_INDEX(@@version,'.',2) WHERE PrefName='MySqlVersion'");//else a Release build asks to back up and optimize the tables
			Exec(connection,"UPDATE userod SET Password=TO_BASE64(UNHEX(MD5(CONVERT('"+PASSWORD+"' USING utf16le)))),IsPasswordResetRequired=0,"
				+"FailedAttempts=0,DateTFail='0001-01-01 00:00:00'");
		}

		///<summary>The practice: 4 dentists and 4 hygienists, 8 operatories, 5,000 patients in families of three, three years of appointments with
		///their procedures, claims, payments, notes and recalls. Written with set statements, so it takes seconds.</summary>
		private void Fill(MySqlConnection connection) {
			Exec(connection,"CREATE TABLE perfnum (n INT NOT NULL PRIMARY KEY) ENGINE=MyISAM");
			Exec(connection,"SET SESSION max_recursive_iterations=200000");//the server stops at 1,000 without a word
			Exec(connection,"INSERT INTO perfnum WITH RECURSIVE r AS (SELECT 0 AS n UNION ALL SELECT n+1 FROM r WHERE n<99999) SELECT n FROM r");
			for(int i=3;i<=COUNT_OPS;i++) {
				CopyRow(connection,"provider","ProvNum",i<=4 ? 1 : 2,i,(i<=4 ? "Abbr='DOC" : "Abbr='HYG")+i+"',LName='Provider"+i+"',FName='Synthetic',ItemOrder="+i);
			}
			for(int i=7;i<=COUNT_OPS;i++) {
				CopyRow(connection,"operatory","OperatoryNum",6,i,"OpName='Hygiene Op "+(i-4)+"',Abbrev='Hyg"+(i-4)+"',ItemOrder="+(i-1));
			}
			Exec(connection,"INSERT INTO apptviewitem (ApptViewNum,OpNum,ProvNum) SELECT 2,n,0 FROM perfnum WHERE n BETWEEN 7 AND 8");
			Exec(connection,"INSERT INTO apptviewitem (ApptViewNum,OpNum,ProvNum) SELECT 2,0,n FROM perfnum WHERE n BETWEEN 3 AND 8");
			Exec(connection,"INSERT INTO userodapptview (UserNum,ClinicNum,ApptViewNum) VALUES (1,0,2)");
			//Patients.
			string[] arrayLast={ "Sampleton","Placeholder","Fixture","Mockford","Example","Testwell","Demoson","Stubbs","Trialton","Fakenham",
				"Dummond","Protowski","Specimen","Modelby","Templeton","Draftman","Mockridge","Sandboxer","Testerly","Examplar" };
			string[] arrayFirst={ "Alex","Jamie","Sam","Morgan","Casey","Robin","Taylor","Jordan","Avery","Riley","Quinn","Rowan","Harper","Dana","Skyler",
				"Reese","Emerson" };
			Exec(connection,"INSERT INTO patient (PatNum,LName,FName,Birthdate,Gender,Position,Address,City,State,Zip,HmPhone,WirelessPhone,Guarantor,PriProv,"
				+"BillingType,DateFirstVisit,HasIns,EstBalance,BalTotal,Bal_0_30,ImageFolder) "
				+"SELECT n,CONCAT(ELT(1+FLOOR((n-1)/3) MOD "+arrayLast.Length+",'"+string.Join("','",arrayLast)+"'),FLOOR((n-1)/3)),"
				+"ELT(1+n MOD "+arrayFirst.Length+",'"+string.Join("','",arrayFirst)+"'),DATE_ADD('1945-01-01',INTERVAL (n*7919) MOD 25000 DAY),n MOD 2,"
				+"IF(n MOD 3=0,2,1),CONCAT(n,' Example Way'),'Sampleville','ZZ','00000',CONCAT('555-01',LPAD(n MOD 100,2,'0')),"
				+"CONCAT('555-01',LPAD((n+7) MOD 100,2,'0')),n-(n-1) MOD 3,1+n MOD 4,40,DATE_SUB(CURDATE(),INTERVAL (n*13) MOD 3000 DAY),"
				+"IF(n MOD 5<3,'I',''),0,0,0,'' FROM perfnum WHERE n BETWEEN 1 AND "+COUNT_PATIENTS);
			Exec(connection,"UPDATE patient SET ImageFolder=CONCAT(LName,FName,PatNum)");
			Exec(connection,"INSERT INTO patientnote (PatNum) SELECT PatNum FROM patient");
			//Insurance: 10 carriers, 40 plans, three patients of five covered.
			Exec(connection,"INSERT INTO carrier (CarrierNum,CarrierName,Address,Phone,ElectID) SELECT 1000+n,CONCAT('Synthetic Dental Plan ',n),"
				+"'1 Example Plaza','555-0199','00000' FROM perfnum WHERE n<10");
			Exec(connection,"INSERT INTO insplan (PlanNum,GroupName,GroupNum,CarrierNum,FeeSched,ClaimFormNum) SELECT 1000+n,CONCAT('Example Group ',n),"
				+"CONCAT('G',n),1000+n MOD 10,53,1 FROM perfnum WHERE n<40");
			Exec(connection,"INSERT INTO benefit (PlanNum,CovCatNum,BenefitType,Percent,MonetaryAmt,TimePeriod,CoverageLevel) "
				+"SELECT p.PlanNum,c.CovCatNum,1,80,-1,2,0 FROM insplan p,covcat c");
			Exec(connection,"INSERT INTO benefit (PlanNum,CovCatNum,BenefitType,Percent,MonetaryAmt,TimePeriod,CoverageLevel) "
				+"SELECT PlanNum,0,5,-1,1500,2,1 FROM insplan");
			Exec(connection,"INSERT INTO inssub (InsSubNum,PlanNum,Subscriber,DateEffective,ReleaseInfo,AssignBen,SubscriberID) SELECT PatNum,1000+PatNum MOD 40,PatNum,"
				+"'2020-01-01',1,1,CONCAT('S',PatNum) FROM patient WHERE HasIns='I'");
			Exec(connection,"INSERT INTO patplan (PatNum,Ordinal,InsSubNum) SELECT PatNum,1,PatNum FROM patient WHERE HasIns='I'");
			//Appointments: every day of the week, so any day a measurement runs on is a working day. perfslot is one row for each appointment.
			Exec(connection,"CREATE TABLE perfslot (AptNum INT NOT NULL AUTO_INCREMENT PRIMARY KEY,D INT NOT NULL,K INT NOT NULL) ENGINE=MyISAM");
			Exec(connection,"INSERT INTO perfslot (D,K) SELECT d.n-900,k.n FROM perfnum d,perfnum k WHERE d.n<1080 AND k.n<"+APPTS_FULL
				+" AND k.n<IF(ABS(d.n-900)<=14,"+APPTS_FULL+","+APPTS_USUAL+") ORDER BY d.n,k.n");
			string sqlTime="DATE_ADD(DATE_ADD(CURDATE(),INTERVAL D DAY),INTERVAL 480+60*FLOOR(K/8) MINUTE)";
			Exec(connection,"INSERT INTO appointment (AptNum,PatNum,AptStatus,Pattern,Confirmed,Op,Note,ProvNum,ProvHyg,AptDateTime,ProcDescript,IsHygiene,"
				+"SecDateTEntry,ProcsColored) SELECT AptNum,2+(AptNum*7919) MOD "+(COUNT_PATIENTS-1)+",IF(D<0,2,1),IF(K MOD 3=0,'//XXXXXXXX','/XXXXXXXX/'),"
				+"(SELECT MIN(DefNum) FROM definition WHERE Category=2),1+K MOD 8,IF(K MOD 4=0,'Synthetic note','') ,1+K MOD 8 MOD 4,IF(K MOD 8>3,5+K MOD 8 MOD 4,0),"
				+sqlTime+",IF(K MOD 8>3,'PerEx, 4BW, Pro','#19-MO-Comp'),K MOD 8>3,"+sqlTime+",'' FROM perfslot");
			//Procedures: three at each hygiene visit, two at each of the others, and two planned for each patient.
			AddProcs(connection,"D0120",62,"K MOD 8>3","");
			AddProcs(connection,"D0274",72,"K MOD 8>3","");
			AddProcs(connection,"D1110",112,"K MOD 8>3","");
			AddProcs(connection,"D2392",214,"K MOD 8<=3","19");
			AddProcs(connection,"D2740",1260,"K MOD 8<=3 AND K MOD 3=0","3");
			AddProcs(connection,"D0220",32,"K MOD 8<=3","19");
			AddPlanned(connection,"D2740",1260,"PatNum>0");
			AddPlanned(connection,"D2392",214,"PatNum MOD 2=0");
			//Claims with their lines for the completed visits of covered patients, and a payment by the patient for the others.
			Exec(connection,"INSERT INTO claim (ClaimNum,PatNum,DateService,DateSent,ClaimStatus,DateReceived,PlanNum,ProvTreat,ClaimFee,InsPayEst,InsPayAmt,ProvBill,"
				+"PatRelat,ClaimType,InsSubNum,ClaimForm,SecDateTEdit) SELECT a.AptNum,a.PatNum,DATE(a.AptDateTime),DATE(a.AptDateTime),"
				+"IF(a.AptDateTime<DATE_SUB(CURDATE(),INTERVAL 30 DAY),'R','S'),DATE(a.AptDateTime),1000+a.PatNum MOD 40,a.ProvNum,0,0,0,1,0,'P',a.PatNum,1,NOW() "
				+"FROM appointment a WHERE a.AptStatus=2 AND a.PatNum MOD 5<3");
			Exec(connection,"INSERT INTO claimproc (ProcNum,ClaimNum,PatNum,ProvNum,FeeBilled,InsPayEst,Status,InsPayAmt,PlanNum,DateCP,ProcDate,DateEntry,InsSubNum,"
				+"Percentage,PercentOverride,AllowedOverride,CopayAmt,PaidOtherIns,CopayOverride,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,"
				+"PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride,CodeSent) SELECT p.ProcNum,p.AptNum,p.PatNum,p.ProvNum,p.ProcFee,p.ProcFee*0.8,"
				+"IF(c.ClaimStatus='R',1,0),IF(c.ClaimStatus='R',p.ProcFee*0.8,0),c.PlanNum,p.ProcDate,p.ProcDate,p.ProcDate,c.InsSubNum,80,-1,-1,-1,-1,-1,0,-1,"
				+"p.ProcFee*0.8,-1,-1,-1,-1,'' FROM procedurelog p INNER JOIN claim c ON c.ClaimNum=p.AptNum WHERE p.ProcStatus=2");
			Exec(connection,"UPDATE claim INNER JOIN (SELECT ClaimNum,SUM(FeeBilled) f,SUM(InsPayEst) e,SUM(InsPayAmt) a FROM claimproc GROUP BY ClaimNum) s "
				+"ON s.ClaimNum=claim.ClaimNum SET claim.ClaimFee=s.f,claim.InsPayEst=s.e,claim.InsPayAmt=s.a");
			//Estimates of the planned work of covered patients.
			Exec(connection,"INSERT INTO claimproc (ProcNum,ClaimNum,PatNum,ProvNum,Status,PlanNum,DateCP,ProcDate,InsSubNum,Percentage,PercentOverride,AllowedOverride,"
				+"CopayAmt,PaidOtherIns,CopayOverride,BaseEst,DedEst,DedEstOverride,InsEstTotal,InsEstTotalOverride,PaidOtherInsOverride,WriteOffEst,WriteOffEstOverride) "
				+"SELECT ProcNum,0,PatNum,ProvNum,6,1000+PatNum MOD 40,ProcDate,ProcDate,PatNum,80,-1,-1,-1,-1,-1,ProcFee*0.8,0,-1,ProcFee*0.8,-1,-1,-1,-1 "
				+"FROM procedurelog WHERE ProcStatus=1 AND PatNum MOD 5<3");
			Exec(connection,"INSERT INTO payment (PayNum,PatNum,PayType,PayDate,PayAmt,DateEntry) SELECT AptNum,PatNum,(SELECT MIN(DefNum) FROM definition WHERE Category=10),"
				+"DATE(AptDateTime),100,DATE(AptDateTime) FROM appointment WHERE AptStatus=2");
			Exec(connection,"INSERT INTO paysplit (PayNum,PatNum,SplitAmt,DatePay,ProcDate,ProvNum,DateEntry,ProcNum) SELECT y.PayNum,y.PatNum,100,y.PayDate,y.PayDate,"
				+"a.ProvNum,y.PayDate,0 FROM payment y INNER JOIN appointment a ON a.AptNum=y.PayNum");
			Exec(connection,"INSERT INTO commlog (PatNum,CommDateTime,CommType,Note,UserNum) SELECT p.PatNum,DATE_SUB(NOW(),INTERVAL (p.PatNum*17+k.n*300) MOD 900 DAY),"
				+"(SELECT MIN(DefNum) FROM definition WHERE Category=27),'Synthetic note of a call.',1 FROM patient p,perfnum k WHERE k.n<3");
			Exec(connection,"INSERT INTO recall (PatNum,DateDueCalc,DateDue,DatePrevious,RecallInterval,RecallTypeNum) SELECT PatNum,"
				+"DATE_ADD(CURDATE(),INTERVAL PatNum MOD 180-60 DAY),DATE_ADD(CURDATE(),INTERVAL PatNum MOD 180-60 DAY),DATE_SUB(CURDATE(),INTERVAL 180 DAY),393216,1 FROM patient");
			//The providers' schedules, 8:00 to 18:00, each in the operatory of the same number.
			Exec(connection,"INSERT INTO schedule (ScheduleNum,SchedDate,StartTime,StopTime,SchedType,ProvNum,Status) SELECT 1+d.n*8+p.n,DATE_ADD(CURDATE(),"
				+"INTERVAL d.n-900 DAY),'08:00:00','18:00:00',1,1+p.n,0 FROM perfnum d,perfnum p WHERE d.n<1080 AND p.n<8");
			Exec(connection,"INSERT INTO scheduleop (ScheduleNum,OperatoryNum) SELECT ScheduleNum,ProvNum FROM schedule");
			//The patient with a long history.
			Exec(connection,"INSERT INTO procedurelog (PatNum,ProcDate,ProcFee,ProcStatus,ProvNum,CodeNum,DateEntryC,DateTP,DateComplete,SecDateEntry,UnitQty,ToothNum,Surf) "
				+"SELECT "+PATNUM_LONG+",DATE_SUB(CURDATE(),INTERVAL 20+n*6 DAY),214,2,1,(SELECT CodeNum FROM procedurecode WHERE ProcCode='D2392'),CURDATE(),CURDATE(),"
				+"CURDATE(),NOW(),1,1+n MOD 32,'MO' FROM perfnum WHERE n<150");
			Exec(connection,"INSERT INTO commlog (PatNum,CommDateTime,CommType,Note,UserNum) SELECT "+PATNUM_LONG+",DATE_SUB(NOW(),INTERVAL n*15 DAY),"
				+"(SELECT MIN(DefNum) FROM definition WHERE Category=27),'Synthetic note of a call.',1 FROM perfnum WHERE n<60");
			Exec(connection,"INSERT INTO payment (PayNum,PatNum,PayType,PayDate,PayAmt,DateEntry) SELECT 900000+n,"+PATNUM_LONG
				+",(SELECT MIN(DefNum) FROM definition WHERE Category=10),DATE_SUB(CURDATE(),INTERVAL n*22 DAY),250,CURDATE() FROM perfnum WHERE n<40");
			Exec(connection,"INSERT INTO paysplit (PayNum,PatNum,SplitAmt,DatePay,ProcDate,ProvNum,DateEntry) SELECT PayNum,PatNum,250,PayDate,PayDate,1,PayDate FROM payment "
				+"WHERE PayNum>=900000");
			Exec(connection,"DROP TABLE perfslot");
			FixZeroDates(connection);
		}

		private static void AddProcs(MySqlConnection connection,string code,double fee,string where,string tooth) {
			Exec(connection,"INSERT INTO procedurelog (PatNum,AptNum,ProcDate,ProcFee,ProcStatus,ProvNum,CodeNum,DateEntryC,DateTP,DateComplete,SecDateEntry,UnitQty,ToothNum,Surf) "
				+"SELECT a.PatNum,a.AptNum,DATE(a.AptDateTime),"+fee.ToString(CultureInfo.InvariantCulture)+",IF(a.AptStatus=2,2,1),IF(a.ProvHyg>0,a.ProvHyg,a.ProvNum),"
				+"(SELECT CodeNum FROM procedurecode WHERE ProcCode='"+code+"'),DATE(a.AptDateTime),DATE(a.AptDateTime),IF(a.AptStatus=2,DATE(a.AptDateTime),'0001-01-01'),"
				+"a.AptDateTime,1,'"+tooth+"',"+(code=="D2392" ? "'MO'" : "''")+" FROM appointment a INNER JOIN perfslot s ON s.AptNum=a.AptNum WHERE "+where);
		}

		private static void AddPlanned(MySqlConnection connection,string code,double fee,string where) {
			Exec(connection,"INSERT INTO procedurelog (PatNum,ProcDate,ProcFee,ProcStatus,ProvNum,CodeNum,DateEntryC,DateTP,SecDateEntry,UnitQty,ToothNum) SELECT PatNum,"
				+"DATE_SUB(CURDATE(),INTERVAL 40 DAY),"+fee.ToString(CultureInfo.InvariantCulture)+",1,PriProv,(SELECT CodeNum FROM procedurecode WHERE ProcCode='"+code+"'),"
				+"DATE_SUB(CURDATE(),INTERVAL 40 DAY),DATE_SUB(CURDATE(),INTERVAL 40 DAY),NOW(),1,'14' FROM patient WHERE "+where);
		}

		///<summary>A copy of a row under a new key, with some columns set.</summary>
		private static void CopyRow(MySqlConnection connection,string table,string column,long key,long keyNew,string set) {
			Exec(connection,"CREATE TEMPORARY TABLE perfcopy SELECT * FROM "+table+" WHERE "+column+"="+key);
			Exec(connection,"UPDATE perfcopy SET "+column+"="+keyNew+","+set);
			Exec(connection,"INSERT INTO "+table+" SELECT * FROM perfcopy");
			Exec(connection,"DROP TEMPORARY TABLE perfcopy");
		}

		///<summary>A date left out of an insert takes the type's zero date where the column has no default; the program writes 0001-01-01.</summary>
		private static void FixZeroDates(MySqlConnection connection) {
			List<string> listCommands=new List<string>();
			using(MySqlCommand command=new MySqlCommand("SELECT TABLE_NAME,COLUMN_NAME FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() "
				+"AND DATA_TYPE IN ('date','datetime') AND IS_NULLABLE='NO' AND COLUMN_DEFAULT IS NULL AND TABLE_NAME<>'perfnum'",connection))
			using(MySqlDataReader reader=command.ExecuteReader()) {
				while(reader.Read()) {
					listCommands.Add("UPDATE `"+reader.GetString(0)+"` SET `"+reader.GetString(1)+"`='0001-01-01' WHERE `"+reader.GetString(1)+"`=0");
				}
			}
			foreach(string text in listCommands) {
				Exec(connection,text);
			}
		}
	}
}
