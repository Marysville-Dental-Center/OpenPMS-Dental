using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;
using OpenPmsDentalBusiness;
using System.Drawing;
using CodeBase;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental.Bridges {
	public class Trojan {
		///<summary>A larger ALLPLANS.TXT is not Trojan's, and is not read.</summary>
		private const long PLANS_BYTES_MAX=100L*1024*1024;

		///<summary>The value under Trojan's install key that names the folder of Trojan's program and files.</summary>
		public const string INSTALL_DIR_VALUE_NAME="INSTALLDIR";
		///<summary>The key the program has always read (HKEY_LOCAL_MACHINE).</summary>
		public const string INSTALL_KEY_PATH="Software\\TROJAN BENEFIT SERVICE";
		///<summary>The key Open Dental's manual names for Trojan (https://www.opendental.com/manual/trojan.html: HKEY_LOCAL_MACHINE\SOFTWARE\Trojan),
		///read after INSTALL_KEY_PATH (N64-A).</summary>
		public const string INSTALL_KEY_PATH_MANUAL="Software\\Trojan";

		///<summary>Trojan's install key in HKEY_LOCAL_MACHINE, or null when it is missing. The caller disposes it. Looked for in this order
		///(GetInstallKeyLookupOrder): Software\TROJAN BENEFIT SERVICE in the 32-bit registry view, where Trojan's 32-bit installer writes it
		///(WOW6432Node on 64-bit Windows) and the 32-bit program has always read it through WOW64 redirection; the same key in the 64-bit view
		///(a 64-bit installer, or a key added by hand with the 64-bit regedit); then Software\Trojan, the key Open Dental's manual names, in the
		///32-bit and the 64-bit view (N64-A, item A4 of docs/specs/native64-survey.md). The first key that has an INSTALLDIR value wins; when none
		///has one, the first key found, so the callers' message for a missing INSTALLDIR stays as before.</summary>
		public static RegistryKey OpenInstallRegistryKey() {
			return FindInstallKey(OpenLocalMachineSubKey,x => x.GetValue(INSTALL_DIR_VALUE_NAME)!=null);
		}

		///<summary>The places OpenInstallRegistryKey looks, in order: (registry view, key path under HKEY_LOCAL_MACHINE).</summary>
		public static List<Tuple<RegistryView,string>> GetInstallKeyLookupOrder() {
			return new List<Tuple<RegistryView,string>> {
				Tuple.Create(RegistryView.Registry32,INSTALL_KEY_PATH),
				Tuple.Create(RegistryView.Registry64,INSTALL_KEY_PATH),
				Tuple.Create(RegistryView.Registry32,INSTALL_KEY_PATH_MANUAL),
				Tuple.Create(RegistryView.Registry64,INSTALL_KEY_PATH_MANUAL),
			};
		}

		///<summary>The lookup of OpenInstallRegistryKey over a registry seam, so tests use a fake one: funcOpen opens (view, path) or returns null,
		///funcHasInstallDir tells whether a key has the INSTALLDIR value. Returns the first key in GetInstallKeyLookupOrder that has it, otherwise
		///the first key found, otherwise null; every other key opened is disposed. A view the system does not have (Registry64 on 32-bit Windows
		///opens the 32-bit view again) only finds the same key twice.</summary>
		public static T FindInstallKey<T>(Func<RegistryView,string,T> funcOpen,Func<T,bool> funcHasInstallDir) where T:class,IDisposable {
			T keyFirst=null;
			foreach(Tuple<RegistryView,string> tupleLocation in GetInstallKeyLookupOrder()) {
				T key=funcOpen(tupleLocation.Item1,tupleLocation.Item2);
				if(key==null) {
					continue;
				}
				if(funcHasInstallDir(key)) {
					keyFirst?.Dispose();
					return key;
				}
				if(keyFirst==null) {
					keyFirst=key;
				}
				else {
					key.Dispose();
				}
			}
			return keyFirst;
		}

		///<summary>HKEY_LOCAL_MACHINE\path in the named registry view, or null when missing or not readable.</summary>
		private static RegistryKey OpenLocalMachineSubKey(RegistryView registryView,string path) {
			try {
				using(RegistryKey registryKeyBase=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,registryView)) {
					return registryKeyBase.OpenSubKey(path);
				}
			}
			catch(Exception ex) {//no access (SecurityException, UnauthorizedAccessException): the next place is tried
				ex.DoNothing();
				return null;
			}
		}

		public static void StartupCheck(){
			//Skip all if not using Trojan.
			Program ProgramCur=Programs.GetCur(ProgramName.Trojan);
			if(ProgramCur==null || !ProgramCur.Enabled) {
				return;
			}
			//Ensure that Trojan has a sane install.
			RegistryKey regKey=OpenInstallRegistryKey();
			string file="";
			if(ODBuild.IsDebug()) {
				file=@"C:\Trojan\ETW\";
				ProcessDeletedPlans(file+@"DELETEDPLANS.TXT");
				ProcessTrojanPlanUpdates(file+@"ALLPLANS.TXT");
			}
			else {
				if(regKey==null || regKey.GetValue("INSTALLDIR")==null) {
					//jsparks: The below is wrong.  The user should create a registry key manually.
					return;
					//The old trojan registry key is missing. Try to locate the new Trojan registry key.
					//regKey=Registry.LocalMachine.OpenSubKey("Software\\Trojan Eligibility");
					//if(regKey==null||regKey.GetValue("INSTALLDIR")==null) {//Unix OS will exit here.
					//	return;
					//}
				}
				//Process DELETEDPLANS.TXT for recently deleted insurance plans.
				file=regKey.GetValue("INSTALLDIR").ToString()+@"\DELETEDPLANS.TXT";//C:\ETW\DELETEDPLANS.TXT

				ProcessDeletedPlans(file);
				//Process ALLPLANS.TXT for new insurance plan information.
				file=regKey.GetValue("INSTALLDIR").ToString()+@"\ALLPLANS.TXT";//C:\ETW\ALLPLANS.TXT
				ProcessTrojanPlanUpdates(file);
			}
		}

		///<summary>Drops every coverage of the plans with this Trojan ID. The ID is cleared last, so that a drop that stopped finds the plan again when the file is read the next
		///time (api-insurance-setup.md, bug 53); the patients' appointments get the plans they have left (bug 48).</summary>
		public static void DropPlans(string trojanID) {
			if(!TrojanDeletedPlans.IsTrojanID(trojanID)) {
				return;//it would be the ID of every plan that is not Trojan's (bug 54)
			}
			InsPlan[] insPlanArray=InsPlans.GetByTrojanID(trojanID);
			for(int i=0;i<insPlanArray.Length;i++) {
				PatPlan[] patPlanArray=PatPlans.GetByPlanNum(insPlanArray[i].PlanNum);
				for(int j=0;j<patPlanArray.Length;j++) {
					PatPlans.Delete(patPlanArray[j].PatPlanNum);
					Appointments.UpdateInsPlansForPat(patPlanArray[j].PatNum);
				}
				InsPlan insPlanOld=insPlanArray[i].Copy();
				insPlanArray[i].PlanNote="PLAN DROPPED BY TROJAN"+Environment.NewLine+insPlanArray[i].PlanNote;
				insPlanArray[i].TrojanID="";
				InsPlans.Update(insPlanArray[i],insPlanOld);
			}
		}

		///<summary>Process the deletion of existing insurance plans.</summary>
		private static void ProcessDeletedPlans(string file){
			ProcessDeletedPlans(file,PrintPendingDeletion,x => MessageBox.Show(x));
		}

		private static void PrintPendingDeletion(DataTable table,Collection<string[]> collectionRecords,bool isTrojan) {
			FormLauncher formLauncher=new FormLauncher(EnumFormName.FormPrintTrojan);
			formLauncher.Show();
			formLauncher.MethodGetVoid(isTrojan ? "PrintDelForTrojan" : "PrintDelForPatients",table,collectionRecords);
		}

		///<summary>Reports the plans of the file, and drops those that are finally deleted. A line that cannot be used is skipped, and the user is told how many were, once, at the
		///end; the file then goes. actionPrint: the report of the patients covered, their records, and whether it is the one for Trojan. actionShow: a message.</summary>
		public static void ProcessDeletedPlans(string file,Action<DataTable,Collection<string[]>,bool> actionPrint,Action<string> actionShow) {
			if(!File.Exists(file)) {
				//Nothing to process.
				return;
			}
			if(!TryReadFile(file,TrojanDeletedPlans.BytesMax,actionShow,out string text) || string.IsNullOrWhiteSpace(text)) {
				//Nothing to process. Don't delete the file in-case Trojan is filling the file right now.
				return;
			}
			TrojanDeletedPlans trojanDeletedPlans=TrojanDeletedPlans.Parse(text);
			Collection<string[]> collectionPatient=trojanDeletedPlans.GetToContact(isTrojan:false);
			Collection<string[]> collectionTrojan=trojanDeletedPlans.GetToContact(isTrojan:true);
			DataTable tablePatient=new DataTable();
			DataTable tableTrojan=new DataTable();
			if(!InsuranceL.TryRead(() => {
				tablePatient=TrojanQueries.GetPendingDeletionTable(collectionPatient);
				tableTrojan=TrojanQueries.GetPendingDeletionTableTrojan(collectionTrojan);
			})) {
				return;//the file stays, and is read again at the next start
			}
			if(collectionPatient.Count>0){
				if(tablePatient.Rows.Count>0){
					actionPrint(tablePatient,collectionPatient,false);
				}
			}
			if(collectionTrojan.Count>0) {
				if(tableTrojan.Rows.Count>0) {
					actionPrint(tableTrojan,collectionTrojan,true);
				}
			}
			//Now that the plans have been reported, drop the plans that are marked finally deleted.
			List<string> listTrojanIDs=trojanDeletedPlans.GetTrojanIDsDeleted();
			for(int i=0;i<listTrojanIDs.Count;i++){
				if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
					if(!InsuranceL.TrySave(() => ImportCalls.DropTrojan(listTrojanIDs[i]))) {
						return;//the file stays, and is read again at the next start
					}
					continue;
				}
				try {
					DropPlans(listTrojanIDs[i]);
				}
				catch(ApplicationException ex) {
					actionShow(ex.Message);
					return;
				}
			}
			if(trojanDeletedPlans.GetSkippedText()!="") {
				actionShow(trojanDeletedPlans.GetSkippedText());
			}
			try {
				File.Delete(file);
			}
			catch(Exception ex) {
				Logger.WriteException(ex,"Trojan");
				actionShow(file+" could not be deleted.  Please delete manually.");
			}
		}

		///<summary>The whole file. False when it is larger than Trojan's can be, which is shown, or when it cannot be read now, for instance because Trojan is writing it: it is read
		///at the next start.</summary>
		private static bool TryReadFile(string file,long bytesMax,Action<string> actionShow,out string text) {
			text="";
			try {
				long bytes=new FileInfo(file).Length;
				if(bytes>bytesMax) {
					Logger.WriteLine("Refused "+Path.GetFileName(file)+": "+bytes+" bytes, more than "+bytesMax,"Trojan");
					actionShow(Lans.g("Trojan","This file is too large to be Trojan's and was not read:")+" "+file);
					return false;
				}
				text=File.ReadAllText(file);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Logger.WriteException(ex,"Trojan");
				return false;
			}
		}

		///<summary>Process existing insurance plan updates from the ALLPLANS.TXT file.</summary>
		private static void ProcessTrojanPlanUpdates(string file){
			if(!File.Exists(file)) {
				//Nothing to process.
				return;
			}
			if(new FileInfo(file).Length>PLANS_BYTES_MAX) {
				TryReadFile(file,PLANS_BYTES_MAX,x => MessageBox.Show(x),out _);//says so
				return;
			}
			MessageBox.Show("Trojan update found.  Please print or save the text file when it opens, then close it.  You will be given a chance to cancel the update after that.");
			ODFileUtils.ProcessStart(file);
			if(!MsgBox.Show("Trojan",MsgBoxButtons.OKCancel,"Trojan plans will now be updated.")) {
				return;
			}
			Cursor.Current=Cursors.WaitCursor;
			string allplantext="";
			using(StreamReader sr=new StreamReader(file)) {
				allplantext=sr.ReadToEnd();
			}
			if(allplantext=="") {
				Cursor.Current=Cursors.Default;
				MessageBox.Show("Could not read file contents: "+file);
				return;
			}
			bool updateBenefits=MsgBox.Show("Trojan",MsgBoxButtons.YesNo,"Also update benefits?  Any customized benefits will be overwritten.");
			bool updateNote=MsgBox.Show("Trojan",MsgBoxButtons.YesNo,"Automatically update plan notes?  Any existing notes will be overwritten.  If you click No, you will be presented with each change for each plan so that you can edit the notes as needed.");
			string[] trojanplans=allplantext.Split(new string[] { "TROJANID" },StringSplitOptions.RemoveEmptyEntries);
			int plansAffected=0;
			int countNoTrojanID=0;
			try {
				for(int i=0;i<trojanplans.Length;i++) {
					trojanplans[i]="TROJANID"+trojanplans[i];
					TrojanObject trojanObject=ProcessTextToObject(trojanplans[i]);
					if(!TrojanDeletedPlans.IsTrojanID(trojanObject.TROJANID)) {
						countNoTrojanID+=trojanObject.BenefitNotes=="" ? 0 : 1;//else only text before the first plan
						continue;
					}
					plansAffected+=ProcessTrojanPlan(trojanObject,updateBenefits,updateNote);
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-INS: the file stays, and every plan of it is saved again at the next start
				Cursor.Current=Cursors.Default;
				InsuranceL.ShowRefusal(ex);
				return;
			}
			catch(Exception e) {//this will happen if user clicks cancel in a note box.
				MessageBox.Show("Error: "+e.Message+"\r\n\r\nWe will need a copy of the ALLPLANS.txt.");
				return;
			}
			Cursor.Current=Cursors.Default;
			string textUpdated=plansAffected.ToString()+" plans updated.";
			if(countNoTrojanID>0) {
				textUpdated+="\r\n"+Lans.g("Trojan","Plans of the file that were skipped because they have no Trojan ID:")+" "+countNoTrojanID;
			}
			MessageBox.Show(textUpdated);
			try{
				File.Delete(file);
			}
			catch{
				MessageBox.Show(file+" could not be deleted.  Please delete manually.");
			}
		}

		///<summary>Returns the number of plans updated: 0 when none here has the Trojan ID, and then nothing is written.  Can throw an exception if user clicks cancel in a note box.</summary>
		public static int ProcessTrojanPlan(TrojanObject troj,bool updateBenefits,bool updateNoteAutomatic){
			Carrier carrier=new Carrier();
			carrier.Phone=troj.ELIGPHONE;
			carrier.ElectID=troj.PAYERID;
			carrier.CarrierName=troj.MAILTO;
			carrier.Address=troj.MAILTOST;
			carrier.City=troj.MAILCITYONLY;
			carrier.State=troj.MAILSTATEONLY;
			carrier.Zip=troj.MAILZIPONLY;
			carrier.NoSendElect=NoSendElectType.SendElect;//regardless of what Trojan says.  Nobody sends paper anymore.
			if(carrier.CarrierName==null || carrier.CarrierName=="") {
				//if, for some reason, carrier is absent from the file, we can't do a thing with it.
				return 0;
			}
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				return ProcessTrojanPlanRouted(troj,carrier,updateBenefits,updateNoteAutomatic);
			}
			InsPlan plan=TrojanQueries.GetPlanWithTrojanID(troj.TROJANID);
			if(plan==null) {
				return 0;//before the carrier is made: Trojan's file has plans of others too (bug 56)
			}
			carrier=Carriers.GetIdentical(carrier);
			//now, save this all to the database.
			troj.CarrierNum=carrier.CarrierNum;
			TrojanQueries.UpdatePlan(troj,plan.PlanNum,updateBenefits);
			plan=InsPlans.RefreshOne(plan.PlanNum);
			InsPlan planOld = plan.Copy();
			if(updateNoteAutomatic) {
				if(plan.PlanNote!=troj.PlanNote) {
					plan.PlanNote=troj.PlanNote;
					InsPlans.Update(plan,planOld);
				}
			}
			else {
				//let user pick note
				if(plan.PlanNote!=troj.PlanNote) {
					string[] notes=new string[2];
					notes[0]=plan.PlanNote;
					notes[1]=troj.PlanNote;
					FormLauncher formLauncher=new FormLauncher(EnumFormName.FormNotePick);
					formLauncher.SetField("StringArrayNotes",notes);
					formLauncher.ShowDialog();
					if(formLauncher.IsDialogOK){
						string noteSelected=formLauncher.GetField<string>("NoteSelected");
						if(plan.PlanNote!=noteSelected) {
							plan.PlanNote=noteSelected;
							InsPlans.Update(plan,planOld);
						}
					}
				}
			}
			return 1;
		}

		///<summary>MA-ROUTE-INS: the plan's note is picked first, then the plan is saved in one request. Returns 0 when no plan has the Trojan ID.</summary>
		private static int ProcessTrojanPlanRouted(TrojanObject troj,Carrier carrier,bool updateBenefits,bool updateNoteAutomatic) {
			InsPlan plan=TrojanQueries.GetPlanWithTrojanID(troj.TROJANID);
			if(plan==null) {
				return 0;
			}
			string planNote=null;
			if(plan.PlanNote!=troj.PlanNote) {
				planNote=updateNoteAutomatic ? troj.PlanNote : PickNote(plan.PlanNote,troj.PlanNote);
			}
			return ImportCalls.ApplyTrojan(troj,carrier,updateBenefits,planNote) ? 1 : 0;
		}

		///<summary>The user's choice of the plan's note and Trojan's; null for neither.</summary>
		private static string PickNote(string notePlan,string noteTrojan) {
			FormLauncher formLauncher=new FormLauncher(EnumFormName.FormNotePick);
			formLauncher.SetField("StringArrayNotes",new string[] { notePlan,noteTrojan });
			formLauncher.ShowDialog();
			if(!formLauncher.IsDialogOK) {
				return null;
			}
			string noteSelected=formLauncher.GetField<string>("NoteSelected");
			return noteSelected==notePlan ? null : noteSelected;
		}

		///<summary>Converts the text for one plan into an object which will then be processed as needed.</summary>
		public static TrojanObject ProcessTextToObject(string text){
			string[] lines=text.Split(new string[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries);
			string line;
			string[] fields;
			int percent;
			double amt;
			string rowVal;
			TrojanObject troj=new TrojanObject();
			troj.BenefitList=new List<Benefit>();
			troj.BenefitNotes="";
			bool usesAnnivers=false;
			Benefit ben;
			Benefit benCrownMajor=null;
			Benefit benCrownOnly=null;
      for(int i=0;i<lines.Length;i++){
				line=lines[i];
				fields=line.Split(new char[] {'\t'});
				if(fields.Length!=3){
					continue;
				}
				//remove any trailing or leading spaces:
				fields[0]=fields[0].Trim();
				fields[1]=fields[1].Trim();
				fields[2]=fields[2].Trim();
				rowVal=fields[2].Trim();
				if(fields[2]==""){
					continue;
				}
				else{//as long as there is data, add it to the notes
					if(troj.BenefitNotes!="") {
						troj.BenefitNotes+="\r\n";
					}
					troj.BenefitNotes+=fields[1]+": "+fields[2];
					if(fields.Length==4) {
						troj.BenefitNotes+=" "+fields[3];
					}
				}
				switch(fields[0]){
					//default://for all rows that are not handled below
					case "TROJANID":
						troj.TROJANID=fields[2];
						break;
					case "ENAME":
						troj.ENAME=fields[2];
						break;
					case "PLANDESC":
						troj.PLANDESC=fields[2];
						break;
					case "ELIGPHONE":
						troj.ELIGPHONE=fields[2];
						break;
					case "POLICYNO":
						troj.POLICYNO=fields[2];
						break;
					case "ECLAIMS":
						if(fields[2]=="YES") {//accepts eclaims
							troj.ECLAIMS=true;
						}
						else {
							troj.ECLAIMS=false;
						}
						break;
					case "PAYERID":
						troj.PAYERID=fields[2];
						break;
					case "MAILTO":
						troj.MAILTO=fields[2];
						break;
					case "MAILTOST":
						troj.MAILTOST=fields[2];
						break;
					case "MAILCITYONLY":
						troj.MAILCITYONLY=fields[2];
						break;
					case "MAILSTATEONLY":
						troj.MAILSTATEONLY=fields[2];
						break;
					case "MAILZIPONLY":
						troj.MAILZIPONLY=fields[2];
						break;
					case "PLANMAX"://eg $3000 per person per year
						if(!fields[2].StartsWith("$"))
							break;
						fields[2]=fields[2].Remove(0,1);
						fields[2]=fields[2].Split(new char[] { ' ' })[0];
						if(CovCats.GetCount(true) > 0) {
							ben=new Benefit();
							ben.BenefitType=InsBenefitType.Limitations;
							ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.General).CovCatNum;
							ben.MonetaryAmt=PIn.Double(fields[2]);
							ben.TimePeriod=BenefitTimePeriod.CalendarYear;
							ben.CoverageLevel=BenefitCoverageLevel.Individual;
							troj.BenefitList.Add(ben.Copy());
						}
						break;
					case "PLANYR"://eg Calendar year or Anniversary year or month renewal
						string monthName=fields[2].Split(new char[] {' '})[0];
						usesAnnivers=true;
						if(fields[2]=="Calendar year" || monthName.In(DateTimeFormatInfo.CurrentInfo.MonthNames)) {
							usesAnnivers=false;
							troj.MonthRenewal=DateTimeFormatInfo.CurrentInfo.MonthNames.ToList().IndexOf(monthName)+1;
						}
						//MessageBox.Show("Warning.  Plan uses Anniversary year rather than Calendar year.  Please verify the Plan Start Date.");
						break;
					case "DEDUCT"://eg There is no deductible
						if(!fields[2].StartsWith("$")) {
							amt=0;
						}
						else {
							fields[2]=fields[2].Remove(0,1);
							fields[2]=fields[2].Split(new char[] { ' ' })[0];
							amt=PIn.Double(fields[2]);
						}
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.Deductible;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.General).CovCatNum;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						ben.MonetaryAmt=amt;
						ben.CoverageLevel=BenefitCoverageLevel.Individual;
						troj.BenefitList.Add(ben.Copy());
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.Deductible;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Diagnostic).CovCatNum;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						ben.MonetaryAmt=0;//amt;
						ben.CoverageLevel=BenefitCoverageLevel.Individual;
						troj.BenefitList.Add(ben.Copy());
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.Deductible;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.RoutinePreventive).CovCatNum;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						ben.MonetaryAmt=0;//amt;
						ben.CoverageLevel=BenefitCoverageLevel.Individual;
						troj.BenefitList.Add(ben.Copy());
						break;
					case "PREV"://eg 100% or 'Incentive begins at 70%' or '80% Endo Major see notes'
						if(rowVal.ToLower()=="not covered") {
							percent=0;
						}
						else {
							percent=ConvertPercentToInt(rowVal);//remove %
						}
						if(percent<0 || percent>100) {
							break;
						}
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Diagnostic).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.RoutinePreventive).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						break;
					case "BASIC":
						if(rowVal.ToLower()=="not covered") {
							percent=0;
						}
						else {
							percent=ConvertPercentToInt(rowVal);//remove %
						}
						if(percent<0 || percent>100) {
							break;
						}
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Restorative).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Endodontics).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Periodontics).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.OralSurgery).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						break;
					case "MAJOR":
						if(rowVal.ToLower()=="not covered") {
							percent=0;
						}
						else {
							percent=ConvertPercentToInt(rowVal);//remove %
						}
						if(percent<0 || percent>100) {
							break;
						}
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Prosthodontics).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						benCrownMajor=new Benefit();
						benCrownMajor.BenefitType=InsBenefitType.CoInsurance;
						benCrownMajor.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Crowns).CovCatNum;
						benCrownMajor.Percent=percent;
						benCrownMajor.TimePeriod=BenefitTimePeriod.CalendarYear;
						//troj.BenefitList.Add(ben.Copy());//later
						break;
					case "CROWNS"://Examples: Paid Major, or 80%.  We will only process percentages.
						if(rowVal.ToLower()=="not covered") {
							percent=0;
						}
						else {
							percent=ConvertPercentToInt(rowVal);//remove %
						}
						if(percent<0 || percent>100) {
							break;
						}
						benCrownOnly=new Benefit();
						benCrownOnly.BenefitType=InsBenefitType.CoInsurance;
						benCrownOnly.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Crowns).CovCatNum;
						benCrownOnly.Percent=percent;
						benCrownOnly.TimePeriod=BenefitTimePeriod.CalendarYear;
						//troj.BenefitList.Add(ben.Copy());
						break;
					case "ORMAX"://eg $3500 lifetime
						if(!fields[2].StartsWith("$")) {
							break;
						}
						fields[2]=fields[2].Remove(0,1);
						fields[2]=fields[2].Split(new char[] { ' ' })[0];
						if(CovCats.GetCount(true) > 0) {
							ben=new Benefit();
							ben.BenefitType=InsBenefitType.Limitations;
							ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Orthodontics).CovCatNum;
							ben.MonetaryAmt=PIn.Double(fields[2]);
							ben.TimePeriod=BenefitTimePeriod.CalendarYear;
							troj.BenefitList.Add(ben.Copy());
						}
						break;
					case "ORPCT":
						if(rowVal.ToLower()=="not covered") {
							percent=0;
						}
						else {
							percent=ConvertPercentToInt(rowVal);//remove %
						}
						if(percent<0 || percent>100) {
							break;
						}
						ben=new Benefit();
						ben.BenefitType=InsBenefitType.CoInsurance;
						ben.CovCatNum=CovCats.GetForEbenCat(EbenefitCategory.Orthodontics).CovCatNum;
						ben.Percent=percent;
						ben.TimePeriod=BenefitTimePeriod.CalendarYear;
						troj.BenefitList.Add(ben.Copy());
						break;
					/*case "FEE":
						if(!ProcedureCodes.IsValidCode(fields[1])) {
							break;//skip
						}
						if(textTrojanID.Text==""){
							break;
						}
						feeSchedNum=Fees.ImportTrojan(fields[1],PIn.PDouble(fields[3]),textTrojanID.Text);
						//the step above probably created a new feeschedule, requiring a reset of the three listboxes.
						resetFeeSched=true;
						break;*/
					case "NOTES"://typically multiple instances
						if(troj.PlanNote!=null && troj.PlanNote!="") {
							troj.PlanNote+="\r\n";
						}
						troj.PlanNote+=fields[2];
						break;
				}//switch
			}//for
			//Set crowns
			if(benCrownOnly!=null){
				troj.BenefitList.Add(benCrownOnly.Copy());
			}
			else if(benCrownMajor!=null){
				troj.BenefitList.Add(benCrownMajor.Copy());
			}
			//set calendar vs serviceyear
			if(usesAnnivers) {
				for(int i=0;i<troj.BenefitList.Count;i++) {
					troj.BenefitList[i].TimePeriod=BenefitTimePeriod.ServiceYear;
				}
			}
			return troj;
		}

		///<summary>Takes a string percentage and returns the integer value.  Returns -1 if no match.</summary>
		private static int ConvertPercentToInt(string percent) {
			Match regMatch=Regex.Match(percent,@"([0-9]+)\%");
			if(regMatch.Success) {
				return PIn.Int(regMatch.Groups[1].Value);
			}
			return -1;
		}



	}

	
}
