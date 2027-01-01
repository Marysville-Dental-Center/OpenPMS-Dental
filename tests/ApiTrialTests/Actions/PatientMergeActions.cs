// Merge Patients and the chart's communication opt-outs, two areas that every practice has through the API already (docs/port-notes/SP-STMT.md, OS-EMAIL.md). The direct side merges by
// MergeBefore; the opt-outs still have their direct way in Edit Patient.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using UnitTestsCore;
using UnitTestsWeb;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class PatientMergeActions {
		private const string FIELD_SAME="Trial same";
		private const string FIELD_OTHER="Trial other";
		private const string FIELD_ONLY="Trial only";
		private const string FIELD_KEPT="Trial kept";
		//Old rows of the start (tools/ApiTrial/old-rows.sql) that a merge handles in a way of its own: each has an action by itself, so that what is allowed for it is allowed for nothing else.
		private const long GUARANTOR_GONE=7000604;
		private const long GUARANTOR_ZERO=7000605;
		private const long DEPENDANT_OF_DEPENDANT=7000603;
		private const long DELETED=7000804;
		private const long MERGED_AND_DELETED=7000813;
		//Rows that make sense only with others, which Arrange makes whole.
		private static readonly string[] _arrayColumnsWithRows=new[] { "patplan.PatNum","inssub.Subscriber","patient.ResponsParty","patient.SuperFamily","discountplansub.PatNum" };

		public static readonly TrialAction[] Actions=new[] {
			Make("A chart made twice is merged",Arrange,x => Merge(x)),
			Make("A chart with a row in every table is merged",x => {
				Arrange(x);
				foreach(string name in Patients.StringArrayPatNumForeignKeys.Except(_arrayColumnsWithRows)) {
					string[] arrayParts=name.Split('.');
					AddRow(arrayParts[0],arrayParts[1],x.Keys["from"]);
				}
				AddRow("taskhist","KeyNum",x.Keys["from"],("ObjectType",((int)TaskObjectType.Patient).ToString()));
				AddRow("famaging","PatNum",x.Keys["from"]);
				AddRow("tsitranslog","PatNum",x.Keys["from"]);
			},x => Merge(x)),
			Make("The visits of both charts, and the recall of the cleaning on the merged one",x => {
				Arrange(x);
				RecallsActions.ArrangeTypes(isSwitchOn:false);
				foreach(string name in new[] { "into","from" }) {
					Patient patient=Patients.GetPat(x.Keys[name]);
					ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",90,DateTime.Today.AddDays(name=="into" ? -400 : -10),provNum:patient.PriProv,clinicNum:Rows.CLINIC);
				}
			},x => Merge(x)),
			Make("Patient fields: one value is taken from the merged chart, one is kept",x => {
				Arrange(x);
				AddFields(x);
			},x => {
				x.Answers["\""+FIELD_KEPT+"\""]=DialogResult.No;
				Merge(x);
			}),
			Unchanged("A merge is given up at the question about a patient field",x => {
				Arrange(x);
				AddFields(x);
			},x => {
				x.Answers["\""+FIELD_OTHER+"\""]=DialogResult.Cancel;
				Merge(x);
			},"the question is answered with Cancel"),
			Unchanged("Two people with other names are not merged",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE patient SET LName='Another',FName='Chris' WHERE PatNum="+POut.Long(x.Keys["from"]));
			},x => {
				x.Answers["do not have the same first name"]=DialogResult.No;
				Merge(x);
			},"the question is answered with No"),
			Unchanged("A chart is not merged into itself",x => {
				Arrange(x);
				x.Keys["from"]=x.Keys["into"];
			},x => Merge(x),"the window refuses it"),
			Make("The merged chart is the guarantor of a family",x => {
				Arrange(x);
				Patient patientFrom=Patients.GetPat(x.Keys["from"]);//new members start with the address of the guarantor, and no two may have the same
				Patient patientFromOld=patientFrom.Copy();
				patientFrom.Email="";
				Patients.Update(patientFrom,patientFromOld);
				x.Keys["member"]=Rows.NewPatient(fName:"Jamie",guarantor:x.Keys["from"]).PatNum;
				x.Keys["child"]=Rows.NewPatient(fName:"Kim",guarantor:x.Keys["from"]).PatNum;
				DataCore.NonQ("UPDATE patient SET ResponsParty="+POut.Long(x.Keys["from"])+" WHERE PatNum="+POut.Long(x.Keys["child"]));
				Guardians.Insert(new Guardian { PatNumChild=x.Keys["child"],PatNumGuardian=x.Keys["from"],Relationship=GuardianRelationship.Mother,IsGuardian=true });
				Guardians.Insert(new Guardian { PatNumChild=x.Keys["child"],PatNumGuardian=x.Keys["member"],Relationship=GuardianRelationship.Father,IsGuardian=true });
				AdjustmentT.MakeAdjustment(x.Keys["member"],45,DateTime.Today.AddDays(-20),clinicNum:Rows.CLINIC);
			},x => Merge(x)),
			Make("The kept chart is a member of the merged one's family",x => {
				x.Keys["from"]=ClaimsWindows.NewOpenedPatient().PatNum;
				x.Keys["into"]=Rows.NewPatient(guarantor:x.Keys["from"]).PatNum;
				x.Keys["member"]=Rows.NewPatient(fName:"Jamie",guarantor:x.Keys["from"]).PatNum;
			},x => Merge(x)),
			Make("The merged chart is a member of another family",x => {
				x.Keys["guarantor"]=Rows.NewPatient("Another","Chris").PatNum;
				x.Keys["into"]=ClaimsWindows.NewOpenedPatient().PatNum;
				x.Keys["from"]=Rows.NewPatient(guarantor:x.Keys["guarantor"]).PatNum;
				AdjustmentT.MakeAdjustment(x.Keys["from"],60,DateTime.Today.AddDays(-20),clinicNum:Rows.CLINIC);
			},x => Merge(x)),
			Make("The merged chart leads a super family",x => {
				Arrange(x);
				Patients.StartSuperFamily(Patients.GetPat(x.Keys["from"]));
			},x => Merge(x)),
			Make("Both charts have insurance",x => {
				Arrange(x);
				AddInsurance(x,"into");
				AddInsurance(x,"from");
			},x => Merge(x)),
			Make("Only the merged chart has insurance",x => {
				Arrange(x);
				AddInsurance(x,"from");
			},x => Merge(x)),
			Make("Only the merged chart has a discount plan",x => {
				Arrange(x);
				AddDiscountPlan(x,"from");
			},x => Merge(x)),
			Make("Both charts have a discount plan",x => {
				Arrange(x);
				AddDiscountPlan(x,"into");
				AddDiscountPlan(x,"from");
			},x => Merge(x)),
			Unchanged("Insurance on one chart and a discount plan on the other",x => {
				Arrange(x);
				AddInsurance(x,"into");
				AddDiscountPlan(x,"from");
			},x => Merge(x),"the window refuses it"),
			Make("Images with the same name in both folders",x => {
				Arrange(x);
				AddImage(x,"into","visit.txt","The kept chart's");
				AddImage(x,"from","visit.txt","The merged chart's");
				AddImage(x,"from","second.txt","Another one");
			},x => Merge(x)),
			Make("The merged chart has a clone, and was a referral source",x => {
				Arrange(x);
				Patient patient=Patients.GetPat(x.Keys["from"]);
				Patient? patientClone=Patients.AddClone(patient,Patients.GetFamily(patient.PatNum),new List<InsPlan>(),new List<InsSub>(),new List<Benefit>(),patient.PriProv,patient.ClinicNum);
				x.Keys["clone"]=patientClone!.PatNum;
				x.Keys["referral"]=ReferralT.CreateReferralWithoutRefAttach(patient.PatNum,fName:"Robin",lName:"Example").ReferralNum;
			},x => Merge(x)),
			Make("The merged chart is deceased",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE patient SET PatStatus="+POut.Int((int)PatientStatus.Deceased)+",DateTimeDeceased='2024-03-04 00:00:00' WHERE PatNum="+POut.Long(x.Keys["from"]));
			},x => Merge(x)),
			Make("A new chart is merged into an old one whose guarantor is 0",x => ArrangeOld(x,"into",GUARANTOR_ZERO),x => Merge(x)),
			Make("An old chart whose guarantor is 0 is merged into a new one",x => ArrangeOld(x,"from",GUARANTOR_ZERO),x => Merge(x)),
			Make("An old chart whose guarantor is gone is merged into a new one",x => ArrangeOld(x,"from",GUARANTOR_GONE),x => Merge(x)),
			//Select Patient never offers a deleted chart: only one that somebody deletes while the window is open comes this far.
			Make("The chart to keep was deleted while the window was open",x => ArrangeOld(x,"into",DELETED),x => Merge(x)),
			Make("The chart to merge was deleted while the window was open",x => ArrangeOld(x,"from",DELETED),x => Merge(x)),
			Make("The chart to keep was merged and deleted before",x => ArrangeOld(x,"into",MERGED_AND_DELETED),x => Merge(x)),
			Make("The chart to merge was merged and deleted before",x => ArrangeOld(x,"from",MERGED_AND_DELETED),x => Merge(x)),
			//This one first: the next one merges the old charts away.
			OfOldCharts(new TrialAction("A new chart is merged into an old one",x => x.Keys["from"]=ClaimsWindows.NewOpenedPatient().PatNum,x => {
				x.Keys["into"]=x.Keys["patient"];
				Merge(x);
			}),GUARANTOR_ZERO,DELETED,MERGED_AND_DELETED),
			OfOldCharts(new TrialAction("An old chart is merged into a new one",x => {
				x.Keys["into"]=ClaimsWindows.NewOpenedPatient().PatNum;
				if(x.Keys["patient"]==DEPENDANT_OF_DEPENDANT) {//as after its account was opened, whether or not the action before did that since the last reset
					DataCore.NonQ("UPDATE patient SET EstBalance=70 WHERE PatNum="+POut.Long(DEPENDANT_OF_DEPENDANT));
					//The merge into this chart gave its guarantor a balance on one side only (SERVED 23): both start this merge without one, or only one side has something to take away.
					DataCore.NonQ("UPDATE patient SET EstBalance=0,BalTotal=0,Bal_0_30=0,Bal_31_60=0,Bal_61_90=0,BalOver90=0 WHERE PatNum="
						+"(SELECT * FROM (SELECT Guarantor FROM patient WHERE PatNum="+POut.Long(DEPENDANT_OF_DEPENDANT)+") guarantor)");
				}
			},x => {
				x.Keys["from"]=x.Keys["patient"];
				Merge(x);
			}),GUARANTOR_GONE,GUARANTOR_ZERO,DELETED,MERGED_AND_DELETED),
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("A patient is saved while their chart is merged",Arrange,x => {
				Patient patient=Patients.GetPat(x.Keys["from"]);
				Patient patientOld=patient.Copy();
				patient.City="Springfield";
				Patients.Update(patient,patientOld);
				Patients.InsertAddressChangeSecurityLogEntry(patientOld,patient);//as Edit Patient; the API writes the line itself
			},Merge,x => {
				SayMerged(x);
				foreach(string name in new[] { "from","into" }) {
					x.Say("The address of "+name,Patients.GetPat(x.Keys[name]).Email);
				}
				//Said above, and taken away here: else the next round's Arrange does it, and changes a patient of this round.
				DataCore.NonQ("UPDATE patient SET Email='' WHERE Email='robin@example.com'");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.PatientMerge },
			new TrialRace("A claim is saved while its patient's chart is merged",x => {
				_=ComputerPrefs.LocalComputer;//as in Arrange
				ClaimsWindows.ArrangeClaim(x);
				x.Keys["from"]=x.Keys["patient"];
				x.Keys["into"]=ClaimsWindows.NewOpenedPatient().PatNum;
			},x => ClaimsWindows.Edit(x,form => Type(form,"textNote","First")),Merge,x => {
				OpenPmsDentalBusiness.Claim claim=Claims.GetClaim(x.Keys["claim"]);
				x.Say("The claim's note",claim.ClaimNote);
				x.Say("The claim is on the kept chart",claim.PatNum==x.Keys["into"]);
				x.Say("Its rows on the kept chart",ClaimProcs.RefreshForClaim(claim.ClaimNum).Count(y => y.PatNum==x.Keys["into"]));
				SayMerged(x);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.PatientMerge,IsSaidAfterOnly=true },
		};

		private static void SayMerged(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["from"]);
			trialContext.Say("The merged chart",patient.PatStatus+", city "+patient.City);
			trialContext.Say("Rows of the merged chart and of the kept one",string.Join(" and ",new[] { "from","into" }.Select(x => Procedures.Refresh(trialContext.Keys[x]).Count+" "+Claims.Refresh(trialContext.Keys[x]).Count)));
		}

		///<summary>For each old chart but those that have an action of their own.</summary>
		private static TrialAction OfOldCharts(TrialAction trialAction,params long[] arrayPatNumsLeftOut) {
			trialAction.Permission=EnumPermType.PatientMerge;
			trialAction.KindsOf="patient";
			trialAction.User=TrialUser.Administrator;
			foreach(long patNum in arrayPatNumsLeftOut) {
				trialAction.RowsLeftOut.Add(patNum,"it has an action of its own");
			}
			return trialAction;
		}

		private static void ArrangeOld(TrialContext trialContext,string name,long patNum) {
			trialContext.Keys[name=="into" ? "from" : "into"]=ClaimsWindows.NewOpenedPatient().PatNum;
			trialContext.Keys[name]=patNum;
			if(patNum==GUARANTOR_ZERO) {//the action before may have left the note of patient 0
				DataCore.NonQ("DELETE FROM patientnote WHERE PatNum=0");
			}
			if(patNum==DELETED) {//an action before may have aged everybody, on the direct side only
				DataCore.NonQ("UPDATE patient SET EstBalance=0,BalTotal=0,Bal_0_30=0,Bal_31_60=0,Bal_61_90=0,BalOver90=0 WHERE PatNum="+POut.Long(patNum));
			}
			if(name=="from" && (patNum==DELETED || patNum==MERGED_AND_DELETED)) {
				//The action before merged a chart into this one, on the direct side only: that chart leaves the family again, and this one is as it was in the start.
				DataCore.NonQ("UPDATE patient SET Guarantor=PatNum WHERE Guarantor="+POut.Long(patNum)+" AND PatNum<>"+POut.Long(patNum));
				DataCore.NonQ("UPDATE patient SET ImageFolder='' WHERE PatNum="+POut.Long(patNum));
				DataCore.NonQ("DELETE FROM patientnote WHERE PatNum="+POut.Long(patNum));
			}
		}

		private static TrialAction Make(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { User=TrialUser.Administrator,Permission=EnumPermType.PatientMerge };
		}

		private static TrialAction Unchanged(string name,Action<TrialContext> arrange,Action<TrialContext> act,string why) {
			TrialAction trialAction=Make(name,arrange,act);
			trialAction.ChangesNothing=why;
			return trialAction;
		}

		#region Rows
		///<summary>Two charts of one person, each with a note, a commlog, work and money of its own.</summary>
		private static void Arrange(TrialContext trialContext) {
			_=ComputerPrefs.LocalComputer;//the pictures that move on the direct side ask for it, and it makes its row
			foreach(string name in new[] { "into","from" }) {
				Patient patient=Rows.NewPatient();
				trialContext.Keys[name]=patient.PatNum;
				PatientNote patientNote=PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
				PatientNote patientNoteOld=patientNote.Copy();
				patientNote.Medical="Medical note, "+name;
				patientNote.Treatment=name=="from" ? "Treatment note, from" : "";
				patientNote.FamFinancial="Financial note, "+name;
				patientNote.ICEName=name=="from" ? "Casey Sample" : "";
				PatientNotes.Update(patientNote,patientNoteOld,patient.Guarantor);
				CommlogT.CreateCommlog(patient.PatNum,"Called, "+name,DateTime.Today.AddDays(-3));
				ProcedureT.CreateProcedure(patient,"D2392",ProcStat.C,"3",200,DateTime.Today.AddDays(-30),provNum:patient.PriProv,clinicNum:Rows.CLINIC,surf:"MO");
				PaymentT.MakePayment(patient.PatNum,50,DateTime.Today.AddDays(-30),provNum:patient.PriProv,clinicNum:Rows.CLINIC);
			}
			Patient patientFrom=Patients.GetPat(trialContext.Keys["from"]);
			Patient patientOld=patientFrom.Copy();
			DataCore.NonQ("UPDATE patient SET Email='' WHERE Email='robin@example.com'");//of the action before; no two may have the same
			patientFrom.Email="robin@example.com";
			Patients.Update(patientFrom,patientOld);
			TaskT.CreateTask(keyNum:patientFrom.PatNum,descript:"Ask for the new address",objectType:TaskObjectType.Patient,userNum:Security.CurUser.UserNum,dateTimeEntry:DateTime.Today.AddDays(-2));
			TaskT.CreateTask(keyNum:patientFrom.PatNum,descript:"Done before",taskStatus:TaskStatusEnum.Done,objectType:TaskObjectType.Patient,userNum:Security.CurUser.UserNum,
				dateTimeEntry:DateTime.Today.AddDays(-9));
			AddRow("ehrpatient","PatNum",patientFrom.PatNum,("MedicaidState","'OR'"));
			AddRow("custreference","PatNum",patientFrom.PatNum,("Note","'From'"),("DateMostRecent","'2025-02-03'"));
			AddRow("custreference","PatNum",trialContext.Keys["into"],("Note","'Into'"),("DateMostRecent","'2024-02-03'"));
			AddRow("inspending","PatNum",patientFrom.PatNum,("PatNumSubscriber",POut.Long(trialContext.Keys["into"])),("Relationship",POut.Int((int)Relat.Spouse)));
		}

		private static void AddFields(TrialContext trialContext) {
			foreach((string name,string valueInto,string valueFrom) in new[] { (FIELD_SAME,"Blue","Blue"),(FIELD_OTHER,"Blue","Green"),(FIELD_KEPT,"One","Two"),(FIELD_ONLY,"","Red") }) {
				PatFieldDefT.UpsertPatFieldDef(name,PatFieldType.Text);
				if(valueInto!="") {
					PatFields.Insert(new PatField { PatNum=trialContext.Keys["into"],FieldName=name,FieldValue=valueInto });
				}
				PatFields.Insert(new PatField { PatNum=trialContext.Keys["from"],FieldName=name,FieldValue=valueFrom });
			}
		}

		private static void AddInsurance(TrialContext trialContext,string name) {
			InsuranceT.AddInsurance(Patients.GetPat(trialContext.Keys[name]),"Example Dental Plan",subscriberID:name+"1234");
		}

		private static void AddDiscountPlan(TrialContext trialContext,string name) {
			DiscountPlanSubT.CreateDiscountPlanSub(trialContext.Keys[name],DiscountPlanT.CreateDiscountPlan("Plan of "+name).DiscountPlanNum);
		}

		private static void AddImage(TrialContext trialContext,string name,string fileName,string text) {
			Patient patient=Patients.GetPat(trialContext.Keys[name]);
			string folder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
			File.WriteAllText(Path.Combine(folder,fileName),text);
			DocumentT.CreateDocument(Patients.GetPat(patient.PatNum),text,DateTime.Today.AddDays(-5),Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,fileName);
		}

		///<summary>A row with nothing in it but the patient: 0, no text and no date in every other column.</summary>
		private static void AddRow(string table,string column,long patNum,params (string Name,string Sql)[] arrayValues) {
			List<string> listNames=new List<string>();
			List<string> listValues=new List<string>();
			DataTable dataTable=DataCore.GetTable("SELECT COLUMN_NAME,DATA_TYPE,EXTRA FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='"+POut.String(table)+"' ORDER BY ORDINAL_POSITION");
			foreach(DataRow dataRow in dataTable.Rows) {
				string name=dataRow["COLUMN_NAME"].ToString()!;
				if(dataRow["EXTRA"].ToString()!.Contains("auto_increment",StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				listNames.Add("`"+name+"`");
				if(name==column) {
					listValues.Add(POut.Long(patNum));
				}
				else if(arrayValues.Any(x => x.Name==name)) {
					listValues.Add(arrayValues.First(x => x.Name==name).Sql);
				}
				else {
					listValues.Add(GetEmpty(dataRow["DATA_TYPE"].ToString()!));
				}
			}
			DataCore.NonQ("INSERT INTO `"+table+"` ("+string.Join(",",listNames)+") VALUES ("+string.Join(",",listValues)+")");
		}

		private static string GetEmpty(string type) {
			switch(type.ToLowerInvariant()) {
				case "date":
					return "'0001-01-01'";
				case "datetime":
				case "timestamp":
					return "'2025-01-02 03:04:05'";
				case "time":
					return "'00:00:00'";
				case "char":
				case "varchar":
				case "text":
				case "tinytext":
				case "mediumtext":
				case "longtext":
				case "blob":
				case "mediumblob":
				case "longblob":
					return "''";
				default:
					return "0";
			}
		}
		#endregion Rows

		///<summary>Merge Patients with both charts chosen, and its Merge.</summary>
		private static void Merge(TrialContext trialContext) {
			long patNumFrom=trialContext.Keys["from"];
			long patNumInto=trialContext.Keys["into"];
			if(!ApiRouting.IsRouted(ApiArea.PatientMerge)) {
				ApiSession apiSession=DirectService.Open((method,path,body) => {
					MergePatientsRequest mergePatientsRequest=DirectService.Read<MergePatientsRequest>(body);
					MergeBefore.Merge(mergePatientsRequest.PatNumFrom,mergePatientsRequest.PatNumInto,mergePatientsRequest.PatFieldsFromMerged??new List<string>());
					return new ApiPatient { PatNum=mergePatientsRequest.PatNumInto };
				});
				ApiPatientMerge.FuncGetSessionOverride=() => apiSession;
			}
			//The window tells the main window about the tasks that moved.
			FieldInfo fieldInfoMain=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic)!;
			object? formOpenDentalBefore=fieldInfoMain.GetValue(null);
			fieldInfoMain.SetValue(null,RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental)));
			try {
				trialContext.Windows[nameof(FormPatientMerge)]=form => {
					Set(form,"_patientTo",OpenPmsDentalBusiness.Api.PatientsArea.PatientForMerge.GetShown(patNumInto));
					Set(form,"_patientFrom",OpenPmsDentalBusiness.Api.PatientsArea.PatientForMerge.GetShown(patNumFrom));
					Press(form,"CheckUIState");
					Press(form,"butMerge_Click");
				};
				using FormPatientMerge formPatientMerge=new FormPatientMerge();
				formPatientMerge.ShowDialog();
			}
			finally {
				ApiPatientMerge.FuncGetSessionOverride=null;
				fieldInfoMain.SetValue(null,formOpenDentalBefore);
			}
			trialContext.Say("Rows still on the merged chart",Commlogs.Refresh(patNumFrom).Count+" "+Documents.GetAllWithPat(patNumFrom).Length+" "+Claims.Refresh(patNumFrom).Count);
		}
	}

	public static class CommOptOutActions {
		public static readonly TrialAction[] Actions=new[] {
			new TrialAction("A patient wants no texts",x => Arrange(x,null),x => Exclude(x,CommOptOutMode.Text)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A patient wants neither texts nor e-mail",x => Arrange(x,null),x => Exclude(x,CommOptOutMode.Text,CommOptOutMode.Email)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A patient wants texts again, still no e-mail",x => Arrange(x,(CommOptOutType.All,CommOptOutType.All)),x => Exclude(x,CommOptOutMode.Email)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A patient wants everything again",x => Arrange(x,(CommOptOutType.All,CommOptOutType.All)),x => Exclude(x)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("The box is not changed for a patient with none",x => Arrange(x,null),x => Exclude(x)) { Permission=EnumPermType.PatientEdit,
				ChangesNothing="nothing is changed in Edit Patient" },
			new TrialAction("A patient who chose some kinds by themselves wants no texts at all",x => Arrange(x,(CommOptOutType.WebSchedRecall,CommOptOutType.WebSchedRecall)),
				x => Exclude(x,CommOptOutMode.Text)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("An old row is changed",x => { },x => {
				x.Keys["patient"]=PIn.Long(DataCore.GetTable("SELECT PatNum FROM commoptout WHERE CommOptOutNum="+POut.Long(x.Keys["commoptout"])).Rows[0][0].ToString());
				Exclude(x,CommOptOutMode.Email);
			}) { KindsOf="commoptout",User=TrialUser.Administrator },
		};

		private static void Arrange(TrialContext trialContext,(CommOptOutType Text,CommOptOutType Email)? optedOut) {
			long patNum=trialContext.Keys["patient"]=ClaimsWindows.NewOpenedPatient().PatNum;
			if(optedOut!=null) {
				CommOptOuts.Upsert(new CommOptOut { PatNum=patNum,OptOutSms=optedOut.Value.Text,OptOutEmail=optedOut.Value.Email });
			}
		}

		///<summary>Edit Patient's "Exclude from" box and Save; none for None.</summary>
		private static void Exclude(TrialContext trialContext,params CommOptOutMode[] arrayModes) {
			long patNum=trialContext.Keys["patient"];
			trialContext.Windows[nameof(FormPatientEdit)]=form => {
				OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(form,"comboExcludeECR");
				for(int i=0;i<comboBox.Items.Count;i++) {//the first is None
					comboBox.SetSelected(i,i==0 ? arrayModes.Length==0 : arrayModes.Contains((CommOptOutMode)(i-1)));
				}
				Press(form,"butSave_Click");
			};
			using FormPatientEdit formPatientEdit=new FormPatientEdit { Patient=Patients.GetPat(patNum),Family=Patients.GetFamily(patNum),IsNew=false };
			trialContext.Say("Closed with",formPatientEdit.ShowDialog());
			CommOptOut commOptOut=CommOptOuts.Refresh(patNum);
			trialContext.Say("Opted out",commOptOut.OptOutSms+" "+commOptOut.OptOutEmail);
		}
	}
}
