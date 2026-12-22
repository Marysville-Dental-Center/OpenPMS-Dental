// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2, the table's "Written from"): gathers what each document is written from, from the
// practice database, without a window: a claim's procedures with their notes, the findings on their teeth and, for perio codes, the readings of those
// teeth; a referral's reason, the visit's notes, the findings and the planned treatment of the teeth referred; a visit's completed procedures and notes,
// what is planned next and the next appointment. Nothing else is read into it, and nothing of another patient: every record is checked against the
// patient. Chart texts go in as they are (the API takes the patient's identifiers out of them); the program adds none. Call it on a background thread.
// Nothing here logs a text.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class DocumentSourceReader {
		private const int _maxVisits=20;
		private const int _maxPlanned=30;
		private static readonly Regex _regexTooth=new Regex(@"(?:#\s*|\b(?:tooth|teeth)\s+)([0-9]{1,2}|[A-T])\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		///<summary>The parts of the mouth a procedure is charted by, and their teeth.</summary>
		private static readonly Dictionary<string,(int first,int last)> _dictAreas=new Dictionary<string,(int,int)>(StringComparer.Ordinal) {
			{ "UR",(1,8) },{ "UL",(9,16) },{ "LL",(17,24) },{ "LR",(25,32) },{ "U",(1,16) },{ "L",(17,32) },
			{ "1",(1,5) },{ "2",(6,11) },{ "3",(12,16) },{ "4",(17,21) },{ "5",(22,27) },{ "6",(28,32) },
		};

		#region The documents
		public static DocumentSources ReadForClaim(OpenPmsDentalBusiness.Claim claim) {
			ToothNumberingNomenclature toothNumbering=GetToothNumbering();
			List<long> listProcNums=ClaimProcs.RefreshForClaim(claim.ClaimNum).Where(x => x.PatNum==claim.PatNum && x.ProcNum>0).Select(x => x.ProcNum)
				.Distinct().ToList();
			List<Procedure> listProcedures=ReadProcedures(claim.PatNum,listProcNums);
			List<string> listTeeth=listProcedures.SelectMany(GetTeeth).Distinct().ToList();
			List<DocumentSource> listSources=listProcedures.Select(x => MakeProcedure(DocumentSource.HeadingClaimProcedures,x,"Procedure, "+Short(x.ProcDate),
				toothNumbering)).ToList();
			listSources.AddRange(ReadNotes(claim.PatNum,listProcedures,toothNumbering));
			listSources.AddRange(ReadFindings(claim.PatNum,listTeeth,toothNumbering));
			List<Procedure> listPerio=listProcedures.Where(x => IsPerio(ProcedureCodes.GetStringProcCode(x.CodeNum))).ToList();
			DocumentSource? documentSource=listPerio.Count==0 ? null : ReadPerio(claim.PatNum,listPerio,toothNumbering);
			if(documentSource!=null) {
				listSources.Add(documentSource);
			}
			return Make(claim.PatNum,claim.ProvTreat,DocumentKind.ClaimNarrative,listSources,toothNumbering);
		}

		///<summary>The visit is the last one on or before the referral's date; the teeth are those of the procedure referred and those the referral's note
		///names, and when there are none, every tooth.</summary>
		public static DocumentSources ReadForReferral(RefAttach refAttach) {
			ToothNumberingNomenclature toothNumbering=GetToothNumbering();
			List<Procedure> listReferred=refAttach.ProcNum==0 ? new List<Procedure>() : ReadProcedures(refAttach.PatNum,new List<long> { refAttach.ProcNum });
			List<string>? listTeeth=listReferred.SelectMany(GetTeeth).Concat(FindTeeth(refAttach.Note,toothNumbering)).Distinct().ToList();
			listTeeth=listTeeth.Count==0 ? null : listTeeth;
			bool hasDate=refAttach.RefDate.Year>1880;
			string specialty=Referrals.TryGetReferral(refAttach.ReferralNum,out Referral referral) && referral!=null && referral.Specialty!=0
				? Defs.GetName(DefCat.ProviderSpecialties,referral.Specialty) : "";
			List<string> listLines=new List<string> { "Referred on "+DocumentRequestText.FormatDate(hasDate ? refAttach.RefDate : DateTime.Today)
				+(specialty=="" ? "" : " to a specialist ("+specialty+")") };
			if(!string.IsNullOrWhiteSpace(refAttach.Note)) {
				listLines.Add("Reason: "+refAttach.Note.Trim());
			}
			listLines.AddRange(listReferred.Select(x => "For: "+GetWhat(x,toothNumbering)));
			List<DocumentSource> listSources=new List<DocumentSource> { new DocumentSource(DocumentSource.HeadingReferral,"The referral and its note",
				"Referrals"+(hasDate ? ", "+Short(refAttach.RefDate) : ""),string.Join("\r\n",listLines)) };
			DateTime dateVisit=GetVisitDates(refAttach.PatNum).FirstOrDefault(x => !hasDate || x<=refAttach.RefDate.Date);
			if(dateVisit!=default) {
				listSources.AddRange(ReadNotes(refAttach.PatNum,ReadCompleted(refAttach.PatNum,dateVisit),toothNumbering));
			}
			listSources.AddRange(ReadFindings(refAttach.PatNum,listTeeth,toothNumbering));
			listSources.AddRange(ReadPlanned(refAttach.PatNum,listTeeth,toothNumbering));
			return Make(refAttach.PatNum,refAttach.ProvNum,DocumentKind.ReferralLetter,listSources,toothNumbering);
		}

		public static DocumentSources ReadForVisit(long patNum,DateTime dateVisit) {
			ToothNumberingNomenclature toothNumbering=GetToothNumbering();
			List<Procedure> listCompleted=ReadCompleted(patNum,dateVisit);
			List<DocumentSource> listSources=listCompleted.Select(x => MakeProcedure(DocumentSource.HeadingCompleted,x,"Completed, "+Short(x.ProcDate),
				toothNumbering)).ToList();
			listSources.AddRange(ReadNotes(patNum,listCompleted,toothNumbering));
			listSources.AddRange(ReadPlanned(patNum,null,toothNumbering));
			Appointment? appointment=Appointments.GetFutureSchedApts(patNum).FirstOrDefault(x => x.PatNum==patNum);
			if(appointment!=null) {
				string procedures=string.Join("; ",Procedures.GetProcsForSingle(appointment.AptNum,false).Where(x => x.PatNum==patNum && x.ProcStatus!=ProcStat.D)
					.OrderBy(x => x.ProcNum).Select(x => GetWhat(x,toothNumbering)));
				listSources.Add(new DocumentSource(DocumentSource.HeadingNext,"The next appointment","Appointment, "+Short(appointment.AptDateTime),
					appointment.AptDateTime.ToString("dddd, MMMM d, yyyy, h:mm tt",CultureInfo.InvariantCulture)+(procedures=="" ? "" : ", for: "+procedures)));
			}
			//The dentist's name goes on the summary where one worked at the visit, else the hygienist's.
			long provNum=listCompleted.OrderBy(x => Providers.GetProv(x.ProvNum)?.IsSecondary??true).Select(x => x.ProvNum).FirstOrDefault();
			DocumentSources documentSources=Make(patNum,provNum,DocumentKind.VisitSummary,listSources,toothNumbering);
			documentSources.Codes=listCompleted.Select(x => x.CodeNum).Distinct().Select(x => ProcedureCodes.GetProcCode(x))
				.Select(x => new DocumentCode(x.CodeNum,x.ProcCode,x.Descript)).ToList();
			documentSources.AftercareTexts=AftercareTexts.ReadFor(documentSources.Codes);
			documentSources.DrugNames=Medications.GetListFromDb().Select(x => x.MedName).Concat(RxDefs.Refresh().Select(x => x.Drug))
				.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			return documentSources;
		}

		///<summary>The days the patient had something completed, the last first.</summary>
		public static List<DateTime> GetVisitDates(long patNum) {
			return Procedures.Refresh(patNum).Where(x => x.ProcStatus==ProcStat.C && x.ProcDate.Year>1880).Select(x => x.ProcDate.Date).Distinct()
				.OrderByDescending(x => x).Take(_maxVisits).ToList();
		}

		private static DocumentSources Make(long patNum,long provNum,DocumentKind documentKind,List<DocumentSource> listSources,
			ToothNumberingNomenclature toothNumbering)
		{
			return new DocumentSources { Items=DocumentSource.SortByHeading(listSources),Names=ReadNames(patNum,provNum,documentKind),ToothNumbering=toothNumbering };
		}
		#endregion The documents

		#region The chart
		///<summary>With their notes, those of this patient alone, not deleted, in the order they were done.</summary>
		private static List<Procedure> ReadProcedures(long patNum,List<long> listProcNums) {
			return Procedures.GetManyProc(listProcNums,includeNote:true).Where(x => x.PatNum==patNum && x.ProcStatus!=ProcStat.D)
				.OrderBy(x => x.ProcDate).ThenBy(x => Tooth.IsValidDB(x.ToothNum) ? Tooth.ToOrdinal(x.ToothNum) : 0)
				.ThenBy(x => ProcedureCodes.GetStringProcCode(x.CodeNum),StringComparer.Ordinal).ThenBy(x => x.ProcNum).ToList();
		}

		private static List<Procedure> ReadCompleted(long patNum,DateTime date) {
			return ReadProcedures(patNum,Procedures.Refresh(patNum).Where(x => x.ProcStatus==ProcStat.C && x.ProcDate.Date==date.Date).Select(x => x.ProcNum).ToList());
		}

		private static DocumentSource MakeProcedure(string heading,Procedure procedure,string from,ToothNumberingNomenclature toothNumbering) {
			string diagnosis=procedure.Dx==0 ? "" : Defs.GetName(DefCat.Diagnosis,procedure.Dx);
			return new DocumentSource(heading,GetWhat(procedure,toothNumbering),from,DocumentRequestText.FormatDate(procedure.ProcDate)+": "
				+GetWhat(procedure,toothNumbering)+", "+GetStatus(procedure.ProcStatus)+(diagnosis=="" ? "" : "; diagnosis: "+diagnosis));
		}

		///<summary>The notes of the procedures, each its own, then the visits' group notes that hold one of them, each once.</summary>
		private static List<DocumentSource> ReadNotes(long patNum,List<Procedure> listProcedures,ToothNumberingNomenclature toothNumbering) {
			HashSet<long> hashSetProcNums=listProcedures.Select(x => x.ProcNum).ToHashSet();
			List<long> listGroupNums=ProcGroupItems.Refresh(patNum).Where(x => hashSetProcNums.Contains(x.ProcNum)).Select(x => x.GroupNum).Distinct().ToList();
			List<DocumentSource> listSources=listProcedures.Where(x => !string.IsNullOrWhiteSpace(x.Note))
				.Select(x => new DocumentSource(DocumentSource.HeadingNotes,"Note of "+GetWhat(x,toothNumbering),"Procedure note, "+Short(x.ProcDate),
					DocumentRequestText.FormatDate(x.ProcDate)+", note of "+GetWhat(x,toothNumbering)+":\r\n"+x.Note.Trim())).ToList();
			listSources.AddRange(ReadProcedures(patNum,listGroupNums).Where(x => !string.IsNullOrWhiteSpace(x.Note))
				.Select(x => new DocumentSource(DocumentSource.HeadingNotes,"The visit's note","Group note, "+Short(x.ProcDate),
					DocumentRequestText.FormatDate(x.ProcDate)+", the visit's note:\r\n"+x.Note.Trim())));
			return listSources;
		}

		///<summary>Conditions charted on the teeth, with their notes; listTeeth null: on any tooth.</summary>
		private static List<DocumentSource> ReadFindings(long patNum,List<string>? listTeeth,ToothNumberingNomenclature toothNumbering) {
			List<long> listProcNums=Procedures.Refresh(patNum).Where(x => x.ProcStatus==ProcStat.Cn && IsOnTeeth(x,listTeeth)).Select(x => x.ProcNum).ToList();
			return ReadProcedures(patNum,listProcNums).Select(x => new DocumentSource(DocumentSource.HeadingFindings,GetWhat(x,toothNumbering),
				"Condition, "+Short(x.ProcDate),DocumentRequestText.FormatDate(x.ProcDate)+": "+GetWhat(x,toothNumbering)
					+(string.IsNullOrWhiteSpace(x.Note) ? "" : "; "+x.Note.Trim()))).ToList();
		}

		///<summary>The active treatment plan's procedures, in the practice's order of priorities.</summary>
		private static List<DocumentSource> ReadPlanned(long patNum,List<string>? listTeeth,ToothNumberingNomenclature toothNumbering) {
			return Procedures.Refresh(patNum).Where(x => x.ProcStatus==ProcStat.TP && IsOnTeeth(x,listTeeth))
				.OrderBy(x => x.Priority==0 ? int.MaxValue : Defs.GetOrder(DefCat.TxPriorities,x.Priority)).ThenBy(x => x.ProcNum).Take(_maxPlanned).Select(x => {
					string priority=x.Priority==0 ? "" : Defs.GetName(DefCat.TxPriorities,x.Priority);
					priority=priority=="" ? "" : ", priority "+priority;
					return new DocumentSource(DocumentSource.HeadingPlanned,GetWhat(x,toothNumbering),"Treatment plan"+priority,GetWhat(x,toothNumbering)+priority);
				}).ToList();
		}

		///<summary>The readings of the procedures' teeth, from the last exam on or before the first of them, else from the first one after.</summary>
		private static DocumentSource? ReadPerio(long patNum,List<Procedure> listPerio,ToothNumberingNomenclature toothNumbering) {
			DateTime dateFirst=listPerio.Min(x => x.ProcDate).Date;
			List<PerioExam> listExams=PerioExams.Refresh(patNum).Where(x => x.PatNum==patNum).OrderBy(x => x.ExamDate).ThenBy(x => x.PerioExamNum).ToList();
			PerioExam? perioExam=listExams.LastOrDefault(x => x.ExamDate.Date<=dateFirst)??listExams.FirstOrDefault();
			if(perioExam==null) {
				return null;
			}
			List<string> listTeeth=listPerio.Any(x => GetTeeth(x).Count==0) ? GetTeeth(1,32) : listPerio.SelectMany(GetTeeth).Distinct().ToList();
			List<PerioMeasure> listMeasures=PerioMeasures.GetAllForExam(perioExam.PerioExamNum);
			List<string> listLines=new List<string>();
			List<string> listWithReadings=new List<string>();
			foreach(string toothNum in listTeeth.OrderBy(x => Tooth.ToOrdinal(x))) {
				int intTooth=Tooth.ToInt(toothNum);
				string readings=PerioReadings.Describe(listMeasures.Where(x => x.IntTooth==intTooth).ToList());
				if(readings=="") {
					continue;
				}
				listLines.Add("Tooth "+Tooth.Display(toothNum,toothNumbering)+": "+readings);
				listWithReadings.Add(toothNum);
			}
			if(listLines.Count==0) {
				return null;
			}
			return new DocumentSource(DocumentSource.HeadingPerio,"Readings of teeth "+Tooth.DisplayRange(string.Join(",",listWithReadings),toothNumbering),
				"Perio Chart, "+Short(perioExam.ExamDate),"Exam of "+DocumentRequestText.FormatDate(perioExam.ExamDate)+", in millimetres, "+PerioReadings.Order+":\r\n"
					+string.Join("\r\n",listLines));
		}

		private static DocumentNames ReadNames(long patNum,long provNum,DocumentKind documentKind) {
			Patient patient=Patients.GetPat(patNum);
			Clinic? clinic=PrefC.HasClinicsEnabled && patient.ClinicNum>0 ? Clinics.GetClinic(patient.ClinicNum) : null;
			string practiceName=string.IsNullOrWhiteSpace(clinic?.Description) ? PrefC.GetString(PrefName.PracticeTitle) : clinic!.Description;
			string phone=string.IsNullOrWhiteSpace(clinic?.Phone) ? PrefC.GetString(PrefName.PracticePhone) : clinic!.Phone;
			Provider? provider=Providers.GetProv(provNum==0 ? Patients.GetProvNum(patient) : provNum);
			string nameFL=(patient.FName+" "+patient.LName).Trim();
			return new DocumentNames {
				PatientName=documentKind!=DocumentKind.VisitSummary ? nameFL : string.IsNullOrWhiteSpace(patient.Preferred) ? patient.FName : patient.Preferred,
				PatientNames=new[] { nameFL,patient.LName+", "+patient.FName,patient.FName,patient.LName,patient.Preferred }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList(),
				DoctorName=provider==null ? "" : provider.GetFormalName(),PracticeName=practiceName,
				PracticePhone=phone.Length==10 ? TelephoneNumbers.ReFormat(phone) : phone,
			};
		}
		#endregion The chart

		#region Rules
		///<summary>CDT's periodontic codes.</summary>
		public static bool IsPerio(string procCode) {
			return procCode.StartsWith("D4",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>The teeth in a note as staff write them ("#30", "tooth 14"), as the database keeps them.</summary>
		public static List<string> FindTeeth(string? note,ToothNumberingNomenclature toothNumbering) {
			return _regexTooth.Matches(note??"").Select(x => x.Groups[1].Value.ToUpperInvariant()).Where(x => Tooth.IsValidEntry(x,toothNumbering))
				.Select(x => Tooth.Parse(x,toothNumbering)).Distinct().ToList();
		}

		///<summary>The teeth a procedure is on, as the database keeps them; none for one of the whole mouth.</summary>
		private static List<string> GetTeeth(Procedure procedure) {
			if(Tooth.IsValidDB(procedure.ToothNum)) {
				return new List<string> { procedure.ToothNum };
			}
			if(!string.IsNullOrWhiteSpace(procedure.ToothRange)) {
				return procedure.ToothRange.Split(',').Select(x => x.Trim()).Where(Tooth.IsValidDB).ToList();
			}
			return !string.IsNullOrEmpty(procedure.Surf) && _dictAreas.TryGetValue(procedure.Surf,out (int first,int last) area) ? GetTeeth(area.first,area.last)
				: new List<string>();
		}

		private static List<string> GetTeeth(int first,int last) {
			return Enumerable.Range(first,last-first+1).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList();
		}

		private static bool IsOnTeeth(Procedure procedure,List<string>? listTeeth) {
			return listTeeth==null || GetTeeth(procedure).Any(listTeeth.Contains);
		}

		///<summary>The code, the practice's own description, the tooth and the surfaces or the part of the mouth.</summary>
		private static string GetWhat(Procedure procedure,ToothNumberingNomenclature toothNumbering) {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procedure.CodeNum);
			string text=(procedureCode.ProcCode+" "+procedureCode.Descript).Trim();
			if(Tooth.IsValidDB(procedure.ToothNum)) {
				text+=", tooth "+Tooth.Display(procedure.ToothNum,toothNumbering);
			}
			else if(!string.IsNullOrWhiteSpace(procedure.ToothRange)) {
				text+=", teeth "+Tooth.DisplayRange(procedure.ToothRange,toothNumbering);
			}
			if(string.IsNullOrWhiteSpace(procedure.Surf)) {
				return text;
			}
			switch(procedureCode.TreatArea) {
				case TreatmentArea.Surf:
					return text+", surfaces "+Tooth.SurfTidyFromDbToDisplay(procedure.Surf,procedure.ToothNum);
				case TreatmentArea.Quad:
					return text+", quadrant "+procedure.Surf;
				case TreatmentArea.Sextant:
					return text+", sextant "+procedure.Surf;
				case TreatmentArea.Arch:
					return text+(procedure.Surf=="U" ? ", upper arch" : ", lower arch");
			}
			return text;
		}

		private static string GetStatus(ProcStat procStat) {
			return procStat==ProcStat.C ? "completed" : procStat==ProcStat.TP || procStat==ProcStat.TPi ? "planned" : "charted";
		}

		private static string Short(DateTime dateTime) {
			return dateTime.ToString("d",CultureInfo.CurrentCulture);
		}

		private static ToothNumberingNomenclature GetToothNumbering() {
			return (ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
		}
		#endregion Rules
	}

	///<summary>One tooth's perio readings in words.</summary>
	public static class PerioReadings {
		public const string Order="facial / lingual, each mesial, middle, distal";

		///<summary>"" for a tooth with no probing depth.</summary>
		public static string Describe(List<PerioMeasure> listMeasures) {
			PerioMeasure? Find(PerioSequenceType perioSequenceType) {
				return listMeasures.FirstOrDefault(x => x.SequenceType==perioSequenceType);
			}
			PerioMeasure? probing=Find(PerioSequenceType.Probing);
			if(probing==null || GetValues(probing).All(x => x<0)) {
				return "";
			}
			List<string> listParts=new List<string> { "probing depths "+Join(GetValues(probing)) };
			PerioMeasure? margin=Find(PerioSequenceType.GingMargin);
			if(margin!=null && GetValues(margin).Any(x => x>0 && x<100)) {//over 100: the gum stands above the crown's edge
				listParts.Add("recession "+Join(GetValues(margin).Select(x => x<0 ? x : Math.Max(0,PerioMeasures.AdjustGMVal(x))).ToList()));
			}
			List<int> listFlags=Find(PerioSequenceType.BleedSupPlaqCalc) is PerioMeasure bleeding ? GetValues(bleeding).Where(x => x>0).ToList() : new List<int>();
			if(listFlags.Any(x => ((BleedingFlags)x & BleedingFlags.Blood)!=0)) {
				listParts.Add("bleeding on probing");
			}
			if(listFlags.Any(x => ((BleedingFlags)x & BleedingFlags.Suppuration)!=0)) {
				listParts.Add("suppuration");
			}
			PerioMeasure? furcation=Find(PerioSequenceType.Furcation);
			if(furcation!=null && GetValues(furcation).Max()>0) {
				listParts.Add("furcation "+GetValues(furcation).Max().ToString(CultureInfo.InvariantCulture));
			}
			PerioMeasure? mobility=Find(PerioSequenceType.Mobility);
			if(mobility!=null && mobility.ToothValue>0) {
				listParts.Add("mobility "+mobility.ToothValue.ToString(CultureInfo.InvariantCulture));
			}
			return string.Join("; ",listParts);
		}

		private static List<int> GetValues(PerioMeasure perioMeasure) {
			return new List<int> { perioMeasure.MBvalue,perioMeasure.Bvalue,perioMeasure.DBvalue,perioMeasure.MLvalue,perioMeasure.Lvalue,perioMeasure.DLvalue };
		}

		private static string Join(List<int> listValues) {
			List<string> listTexts=listValues.Select(x => x<0 ? "-" : x.ToString(CultureInfo.InvariantCulture)).ToList();
			return string.Join(" ",listTexts.Take(3))+" / "+string.Join(" ",listTexts.Skip(3));
		}
	}
}
