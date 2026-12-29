// READS-G10: the Family module (docs/port-notes/READS-S3.md): everything that it shows of a patient, as it takes it from its data, and a masked number that somebody asks to see.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace ApiTrialTests.Reads {
	public static class FamilyReads {
		private const string TABLE=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Family, a patient as the module shows them") { Covers=new[] { "FamilyModules.GetLoadData" },Operations=new[] { ApiOperations.GetFamilyModule },
				Rights=new[] { EnumPermType.FamilyModule },Writes=new[] { EnumPermType.FamilyModule },IsLineEachTime=true,IsReread=true,
				Cases=x => GetPatNums(x).SelectMany((y,index) => index==0 ? new[] { (y,false),(y,true) } : new[] { (y,false) }).Select(z => MakeFamily(z.Item1,z.Item2)) };
			yield return MakeShow("Patients.ViewSsn",EnumPermType.PatientSSNView,"SSN!=''",
				x => Patients.ViewSsn(x.PatNum,x.SSN,PatientImports.FieldViewPlace.FamilyModule));
			yield return MakeShow("Patients.ViewBirthdate",EnumPermType.PatientDOBView,"Birthdate>='1880-01-01'",
				x => Patients.ViewBirthdate(x.PatNum,x.Birthdate,PatientImports.FieldViewPlace.FamilyModule));
		}

		///<summary>Each showing writes its line, also the same one again.</summary>
		private static ReadTrial MakeShow(string method,EnumPermType permType,string where,Func<Patient,object?> show) {
			return new ReadTrial(method) { Covers=new[] { method },Operations=new[] { ApiOperations.ShowPatientField },Rights=new[] { permType },Writes=new[] { permType },IsLineEachTime=true,
				Cases=x => x.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 AND "+where+" ORDER BY PatNum LIMIT 3").Select(y => {
					Patient patient=Patients.GetPat(y);
					return new ReadCase("PatNum "+y,() => show(patient));
				}) };
		}

		private static ReadCase MakeFamily(long patNum,bool isOpenedTwice) {
			return new ReadCase("PatNum "+patNum+(isOpenedTwice ? ", opened twice" : ""),() => Show(FamilyModules.GetLoadData(patNum,doCreateSecLog:true),isRouted:false),
					() => Show(FamilyModules.GetLoadData(patNum,doCreateSecLog:true),isRouted:true)) { Rules=new ReadRules {
						Keys={ [TABLE+"Members"]="PatNum",[TABLE+"PatPlans"]="PatPlanNum",[TABLE+"InsSubs"]="InsSubNum",[TABLE+"InsPlans"]="PlanNum",[TABLE+"Benefits"]="BenefitNum",[TABLE+"Recalls"]="RecallNum",
							[TABLE+"PatFields"]="PatFieldNum",[TABLE+"PatFieldsSuperFamily"]="PatNum,FieldName",[TABLE+"Clones"]="PatNum",[TABLE+"SuperFamily"]="PatNum",[TABLE+"Facts"]="Fact" },
						TablesWithoutOrder=new[] { TABLE+"PatFieldsSuperFamily" } },IsOpenedTwice=isOpenedTwice };//a field is found by its name
		}

		#region The patients
		///<summary>A few of each kind: with a large family, insurance, a discount plan, a super family, clones, fields, referrals, a picture, pop-ups, without a birth date, merged, and of each status.
		///An archived one is refused to whoever may not open it, which the program does after it has read.</summary>
		internal static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT Guarantor FROM patient WHERE Guarantor>0 GROUP BY Guarantor ORDER BY COUNT(*) DESC,Guarantor LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE PatNum!=Guarantor AND PatStatus=0 ORDER BY PatNum LIMIT 1");
			foreach(string table in new[] { "patplan","discountplansub","patfield","refattach","guardian","payortype","popup","inspending","patrestriction","recall" }) {
				string column=table=="guardian" ? "PatNumChild" : "PatNum";
				Add("SELECT "+column+" FROM "+table+" WHERE "+column+">0 GROUP BY "+column+" ORDER BY COUNT(*) DESC,"+column+" LIMIT 2");
			}
			Add("SELECT PatNum FROM document WHERE ImgType=2 AND PatNum>0 GROUP BY PatNum ORDER BY PatNum LIMIT 1");
			Add("SELECT SuperFamily FROM patient WHERE SuperFamily>0 GROUP BY SuperFamily ORDER BY COUNT(*) DESC,SuperFamily LIMIT 2");
			Add("SELECT PatNumFrom FROM patientlink ORDER BY PatientLinkNum LIMIT 2");
			Add("SELECT PatNumTo FROM patientlink ORDER BY PatientLinkNum LIMIT 2");
			Add("SELECT PatNum FROM patient WHERE Birthdate<'1880-01-01' ORDER BY PatNum LIMIT 1");
			bool isArchivedAllowed=Security.IsAuthorized(EnumPermType.ArchivedPatientSelect,true);
			foreach(PatientStatus patientStatus in Enum.GetValues<PatientStatus>()) {
				Add("SELECT PatNum FROM patient WHERE PatStatus="+(int)patientStatus+" ORDER BY PatNum LIMIT 1");
			}
			HashSet<long> hashSetArchived=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus="+(int)PatientStatus.Archived));
			listPatNums=listPatNums.Distinct().Where(x => isArchivedAllowed || !hashSetArchived.Contains(x)).ToList();
			//A subscription without its plan is repaired by the program while it reads, with a line each time. The API only names it, and the module then asks for the repair (docs/port-notes/READS-S3.md, A1).
			HashSet<long> hashSetWithoutPlan=new HashSet<long>(readData.GetNums("SELECT DISTINCT patplan.PatNum FROM patplan LEFT JOIN inssub ON inssub.InsSubNum=patplan.InsSubNum "
				+"LEFT JOIN insplan ON insplan.PlanNum=inssub.PlanNum WHERE insplan.PlanNum IS NULL"));
			listPatNums.RemoveAll(x => hashSetWithoutPlan.Contains(x));
			//A patient without notes gets the row for them when the program reads it first. That is none of the reading that is compared.
			listPatNums.RemoveAll(x => Patients.GetPat(x)==null);
			listPatNums.ForEach(x => PatientNotes.Refresh(x,Patients.GetPat(x).Guarantor));
			return listPatNums;
		}
		#endregion The patients

		#region What the module shows
		///<summary>The columns of the rows that the specification serves, or those named. A value that is not known is told as such.</summary>
		internal static DataTable MakeRows<T>(string name,IEnumerable<T?>? rows,params string[] arrayColumns) where T:TableBase {
			DataTable table=new DataTable(name);
			HashSet<string> hashSetNotServed=new HashSet<string>(arrayColumns.Length>0 || typeof(T)==typeof(OpenPmsDentalBusiness.Recall) ? Enumerable.Empty<string>() : ApiRowTables.Get(typeof(T)).NotServed.Keys,StringComparer.Ordinal);
			List<FieldInfo> listFields=ApiRowTable.GetDbFields(typeof(T)).Where(x => arrayColumns.Length==0 ? !hashSetNotServed.Contains(x.Name) : arrayColumns.Contains(x.Name)).ToList();
			if(arrayColumns.Length>0 && listFields.Count!=arrayColumns.Length) {
				throw new ArgumentException(name+" has no column "+string.Join(", ",arrayColumns.Except(listFields.Select(x => x.Name)))+".");
			}
			listFields.ForEach(x => table.Columns.Add(x.Name,typeof(object)));
			foreach(T? row in rows??Enumerable.Empty<T?>()) {
				if(row!=null) {
					table.Rows.Add(listFields.Select(x => ApiLeftOut.IsNotKnown(row,x.Name) ? ReadTable.NOT_KNOWN : x.GetValue(row)).ToArray());
				}
			}
			return table;
		}

		///<summary>The patients of a family as a module shows them to this user.</summary>
		internal static DataTable MakeMembers(string name,IEnumerable<Patient> listPatients,bool isRouted) {
			DataTable table=MakeRows(name,listPatients);
			Mask(table,isRouted);
			return table;
		}

		///<summary>The number and the birth date as this user is shown them. isRouted: the masks are already in the answer; one that is missing there is seen.</summary>
		internal static void Mask(DataTable table,bool isRouted) {
			foreach(DataRow dataRow in table.Rows) {
				string ssn=(string)(dataRow[nameof(Patient.SSN)]??"");
				dataRow[nameof(Patient.SSN)]=Patients.SSNFormatHelper(ssn,!isRouted && Patients.IsSsnHidden());
				if(table.Columns.Contains(nameof(Patient.Birthdate)) && Patients.IsBirthdateHidden() && (!isRouted || Equals(dataRow[nameof(Patient.Birthdate)],ReadTable.NOT_KNOWN))) {
					dataRow[nameof(Patient.Birthdate)]=DateTime.MinValue;
				}
			}
		}

		///<summary>By the module's own way from its data to the screen (ControlFamily), and only the parts that the practice shows. isRouted: the masks are already in the answer; one that is missing there is seen.</summary>
		private static DataSet Show(FamilyModules.LoadData loadData,bool isRouted) {
			FamilyModuleParts parts=FamilyModuleQuestion.GetPartsShown();
			DataSet dataSet=new DataSet();
			DataTable tableFacts=new DataTable("Facts") { Columns={ "Fact","Value" } };
			void AddFact(string fact,object? value) => tableFacts.Rows.Add(fact,ReadResult.ToText(value));
			dataSet.Tables.Add(MakeRows("Members",loadData.Fam.ListPats));
			Mask(dataSet.Tables["Members"]!,isRouted);
			foreach(Patient patient in loadData.Fam.ListPats) {
				AddFact("age of "+patient.PatNum,loadData.GetAgeText(patient));
				AddFact("merged "+patient.PatNum,PatientLinks.WasPatientMerged(patient.PatNum,loadData.ListMergeLinks));
			}
			AddFact("patient",loadData.Pat.PatNum);
			dataSet.Tables.Add(MakeRows("PatientNote",new[] { loadData.PatNote }));
			dataSet.Tables.Add(MakeRows("PatPlans",loadData.ListPatPlans));
			//Of the patient's own coverage; the database's reading has the whole family's
			List<InsSub> listInsSubs=loadData.ListPatPlans.Select(x => loadData.ListInsSubs.Find(y => y.InsSubNum==x.InsSubNum)!).Where(x => x!=null).Distinct().ToList();
			List<InsPlan> listInsPlans=listInsSubs.Select(x => loadData.ListInsPlans.Find(y => y.PlanNum==x.PlanNum)!).Where(x => x!=null).Distinct().ToList();
			dataSet.Tables.Add(MakeRows("InsSubs",listInsSubs));
			dataSet.Tables.Add(MakeRows("InsPlans",listInsPlans));
			listInsSubs.ForEach(x => AddFact("subscriber "+x.Subscriber,loadData.GetPatientNamed(x.Subscriber).GetNameFL()));
			listInsPlans.ForEach(x => AddFact("carrier and employer of plan "+x.PlanNum,loadData.GetCarrierName(x)+", "+loadData.GetEmployerName(x.EmployerNum)));
			dataSet.Tables.Add(MakeRows("Benefits",loadData.ListBenefits));
			dataSet.Tables.Add(MakeRows("DiscountPlanSub",new[] { loadData.DiscountPlanSub }));
			dataSet.Tables.Add(MakeRows("DiscountPlan",new[] { loadData.DiscountPlan }));
			if(parts.HasFlag(FamilyModuleParts.InsHistory)) {
				AddHistory(loadData,AddFact);
				dataSet.Tables.Add(MakeRows("InsPendings",loadData.ListInsPendings??InsPendings.GetForPat(loadData.Pat.PatNum)));
			}
			dataSet.Tables.Add(MakeRows("Recalls",loadData.ListRecalls));
			dataSet.Tables.Add(MakeRows("PatFields",loadData.ArrPatFields));
			if(parts.HasFlag(FamilyModuleParts.Referrals)) {
				dataSet.Tables.Add(MakeRows("Referrals",loadData.ListRefAttaches));
			}
			if(parts.HasFlag(FamilyModuleParts.Guardians)) {
				dataSet.Tables.Add(MakeRows("Guardians",loadData.ListGuardians));
				loadData.ListGuardians.ForEach(x => AddFact("guardian "+x.PatNumGuardian,loadData.GetPatientNamed(x.PatNumGuardian).GetNameFirst()));
			}
			if(parts.HasFlag(FamilyModuleParts.PatRestrictions)) {
				dataSet.Tables.Add(MakeRows("Restrictions",loadData.ListPatRestricts));
			}
			if(parts.HasFlag(FamilyModuleParts.PayorType)) {
				AddFact("payor type",loadData.PayorTypeDesc);
			}
			if(parts.HasFlag(FamilyModuleParts.ResponsParty)) {
				AddFact("responsible party",loadData.Pat.ResponsParty==0 ? "" : (loadData.ResponsibleParty??Patients.GetLim(loadData.Pat.ResponsParty)).GetNameLF());
			}
			if(parts.HasFlag(FamilyModuleParts.Discharge)) {
				AddFact("discharged",loadData.DischargeDate??EhrPatients.Refresh(loadData.Pat.PatNum).DischargeDate);
			}
			if(parts.HasFlag(FamilyModuleParts.Picture)) {
				dataSet.Tables.Add(MakeRows("Picture",new[] { loadData.PatPict },"DocNum","PatNum","DocCategory","FileName","ImgType","IsFlipped","DegreesRotated","CropX","CropY","CropW","CropH","WindowingMin","WindowingMax"));
			}
			if(parts.HasFlag(FamilyModuleParts.SuperFamily)) {
				dataSet.Tables.Add(MakeRows("SuperFamily",loadData.SuperFamilyMembers,"PatNum","Guarantor","SuperFamily","LName","FName","MiddleI","Preferred","PatStatus","HasSuperBilling"));
				dataSet.Tables.Add(MakeRows("PatFieldsSuperFamily",loadData.ListPatFieldsSuperFam,"PatNum","FieldName","FieldValue"));
				AddFact("heads of the super family",string.Join(", ",loadData.SuperFamilyGuarantors.Select(x => x.PatNum)));
				loadData.SuperFamilyMembers.ForEach(x => AddFact("merged, of the super family "+x.PatNum,PatientLinks.WasPatientMerged(x.PatNum,loadData.ListMergeLinks)));
			}
			if(parts.HasFlag(FamilyModuleParts.Clones)) {
				dataSet.Tables.Add(MakeRows("Clones",loadData.ListPatientsClones,"PatNum","LName","FName","MiddleI","Preferred","PatStatus","ClinicNum"));
				loadData.ListPatientsClones.ForEach(x => AddFact("specialty of the clone "+x.PatNum,loadData.ListDefLinksSpecialty.Find(y => y.FKey==x.PatNum)?.DefNum??0));
			}
			dataSet.Tables.Add(tableFacts);
			return dataSet;
		}

		///<summary>As ControlFamily fills the rows of Insurance History.</summary>
		private static void AddHistory(FamilyModules.LoadData loadData,Action<string,object?> actionAddFact) {
			List<DbProcedure> listProcedures=loadData.ListInsHistDates!=null ? new List<DbProcedure>() : Procedures.GetProcsByStatusForPat(loadData.Pat.PatNum,new[] { ProcStat.EO,ProcStat.C });
			List<DbClaimProc> listClaimProcs=ClaimProcs.GetForProcs(listProcedures.Select(x => x.ProcNum).ToList())
				.FindAll(x => x.Status==ClaimProcStatus.InsHist || x.Status==ClaimProcStatus.Received);
			foreach(InsHistCategory insHistCategory in InsHistCategories.GetAll()) {
				foreach(PatPlan patPlan in loadData.ListPatPlans) {
					HashSet<long> hashSetProcNums=new HashSet<long>(listClaimProcs.Where(x => x.InsSubNum==patPlan.InsSubNum).Select(x => x.ProcNum));
					actionAddFact("history "+insHistCategory.Key+" of coverage "+patPlan.PatPlanNum.ToString(CultureInfo.InvariantCulture),loadData.ListInsHistDates!=null
						? loadData.GetInsHistText(patPlan.PatPlanNum,insHistCategory.Key) : InsHistDates.GetDatesText(listProcedures.FindAll(x => hashSetProcNums.Contains(x.ProcNum)),insHistCategory));
				}
			}
		}
		#endregion What the module shows
	}
}
