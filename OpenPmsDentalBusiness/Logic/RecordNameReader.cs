// NAMES (docs/specs/record-names.md, section 4): the names of the records one screen shows, read from the practice database in one query a kind
// (never on the UI thread for a screen that may name many). The reads are the program's own (Claims, Patients, ...), as its windows read them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class RecordNameReader {
		///<summary>The most records named on one screen; more are left with their numbers (an alert list is at most a few hundred rows).</summary>
		public const int MaxRecords=500;

		///<summary>Tests only: answers in place of the OpenPMS API.</summary>
		public static Func<IReadOnlyList<(RecordKind kind,long num)>,IEnumerable<Api.ApiRecordReference>>? FuncAskApi { get; set; }

		///<summary>READS-SIGNALS: getRecordNames, one question for all the records of a screen. The API names each as this user may see it and says which names it withholds, so nothing is hidden here once more.
		///</summary>
		private static IEnumerable<Api.ApiRecordReference> AskApi(List<(RecordKind kind,long num)> listRecords) {
			return Api.SetupLists.SetupListCalls.Send<Api.ReferenceRecordNames>(new Api.ApiCall(Api.ApiOperations.GetRecordNames) {
				Body=new Api.ReferenceRecordNameRequest { Records=listRecords.ConvertAll(x => new Api.ReferenceRecordNameRequestRecordsItem { Kind=RecordNames.GetApiKind(x.kind),Num=x.num }) } }).Value!.References;
		}

		///<summary>Null: the names are read from the database.</summary>
		private static RecordNameBook? ReadFromApi(IEnumerable<(RecordKind kind,long num)> enumerableRecords) {
			if(!Api.ApiRouting.IsReadOn()) {
				return null;
			}
			List<(RecordKind kind,long num)> listRecords=enumerableRecords.Where(x => x.num>0).Distinct().Take(MaxRecords).ToList();
			if(listRecords.Count==0) {
				return new RecordNameBook();
			}
			try {
				return Api.TasksArea.TaskReferenceNames.GetBook(FuncAskApi?.Invoke(listRecords)??AskApi(listRecords));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//as Try: the numbers stay
				Logger.WriteLine("NAMES: the names could not be asked for: "+ex.GetType().Name,"RecordNames");
				return new RecordNameBook();
			}
		}

		///<summary>Reads the names of the records (a record not found is named gone, "a deleted claim"). A kind whose read fails is left out, so its
		///texts keep their numbers; the failure is logged by kind only. Never throws.</summary>
		public static RecordNameBook Read(IEnumerable<(RecordKind kind,long num)> enumerableRecords) {
			return ReadFromApi(enumerableRecords)??ReadCore(enumerableRecords,null);
		}

		///<summary>Read; funcHide, when given, hides what the user may not see in the names of the records a task's text mentions (ReadAsSeen).</summary>
		private static RecordNameBook ReadCore(IEnumerable<(RecordKind kind,long num)> enumerableRecords,Func<RecordNameBook,RecordNameBook>? funcHide) {
			RecordNameBook recordNameBook=new RecordNameBook();
			List<(RecordKind kind,long num)> listRecords=enumerableRecords.Where(x => x.num>0).Distinct().Take(MaxRecords).ToList();
			if(listRecords.Count==0) {
				return recordNameBook;
			}
			Dictionary<long,Patient> dictPatients=new Dictionary<long,Patient>();
			//Claims first: a delivery or a mailing is named by its claim, and their patients are read with the rest.
			List<long> listClaimNums=Nums(listRecords,RecordKind.Claim);
			List<Claim> listClaims=Try(RecordKind.Claim,() => Claims.GetClaimsFromClaimNums(listClaimNums))??new List<Claim>();
			List<Appointment> listAppointments=Try(RecordKind.Appointment,() => Appointments.GetMultApts(Nums(listRecords,RecordKind.Appointment)))
				??new List<Appointment>();
			List<Procedure> listProcedures=Try(RecordKind.Procedure,() => Procedures.GetManyProc(Nums(listRecords,RecordKind.Procedure),false))
				??new List<Procedure>();
			List<Task> listTasks=Try(RecordKind.Task,() => Tasks.GetMany(Nums(listRecords,RecordKind.Task)))??new List<Task>();
			List<Payment> listPayments=Try(RecordKind.Payment,() => Payments.GetPayments(Nums(listRecords,RecordKind.Payment)))??new List<Payment>();
			//NAMES-2 (record-names-2.md, section 3): the program's own kinds; those named by their patient are read before the patients.
			List<Adjustment>? listAdjustments=ReadList(listRecords,RecordKind.Adjustment,x => Adjustments.GetMany(x));
			List<Statement>? listStatements=ReadList(listRecords,RecordKind.Statement,x => Statements.GetStatements(x));
			List<PayPlan>? listPayPlans=ReadList(listRecords,RecordKind.PayPlan,x => x.Select(y => PayPlans.GetOne(y)).Where(y => y!=null).ToList());
			List<long> listPatNums=Nums(listRecords,RecordKind.Patient)
				.Concat(listClaims.Select(x => x.PatNum)).Concat(listAppointments.Select(x => x.PatNum)).Concat(listProcedures.Select(x => x.PatNum))
				.Concat(listPayments.Select(x => x.PatNum)).Concat((listAdjustments??new List<Adjustment>()).Select(x => x.PatNum))
				.Concat((listStatements??new List<Statement>()).Select(x => x.PatNum)).Concat((listPayPlans??new List<PayPlan>()).Select(x => x.PatNum)).Where(x => x>0).Distinct().ToList();
			List<Patient>? listPatients=Try(RecordKind.Patient,() => Patients.GetLimForPats(listPatNums,doIncludeClinicNum:true));
			if(listPatients!=null) {
				dictPatients=listPatients.GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First());
			}
			string GetPatientName(long patNum) {
				return dictPatients.TryGetValue(patNum,out Patient? patient) ? patient.GetNameLF() : "";
			}
			if(listClaims!=null && listClaimNums.Count>0) {
				List<InsPlan> listInsPlans=Try(RecordKind.InsPlan,() => InsPlans.GetPlans(listClaims.Select(x => x.PlanNum).Distinct().ToList()))??new List<InsPlan>();
				foreach(long claimNum in listClaimNums) {
					Claim? claim=listClaims.FirstOrDefault(x => x.ClaimNum==claimNum);
					if(claim==null) {
						recordNameBook.Add(RecordNames.GetGone(RecordKind.Claim,claimNum));
						continue;
					}
					InsPlan? insPlan=listInsPlans.FirstOrDefault(x => x.PlanNum==claim.PlanNum);
					string carrierName=insPlan==null ? "" : Try(RecordKind.Carrier,() => Carriers.GetName(insPlan.CarrierNum))??"";
					recordNameBook.Add(RecordNames.GetClaimName(new ClaimNameFacts { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,
						PatientName=GetPatientName(claim.PatNum),DateService=claim.DateService,ClaimType=claim.ClaimType??"",CarrierName=carrierName,
						ClaimFee=claim.ClaimFee,ClaimStatus=claim.ClaimStatus??"",DateSent=claim.DateSent,DateReceived=claim.DateReceived }).WithClinic(claim.ClinicNum));
				}
			}
			foreach(long patNum in Nums(listRecords,RecordKind.Patient)) {
				if(listPatients==null) {
					break;
				}
				recordNameBook.Add(dictPatients.ContainsKey(patNum)
					? RecordNames.GetPlainName(RecordKind.Patient,patNum,GetPatientName(patNum),patNum).WithClinic(dictPatients[patNum].ClinicNum)
					: RecordNames.GetGone(RecordKind.Patient,patNum));
			}
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Appointment),RecordKind.Appointment,listAppointments,x => x.AptNum,
				x => RecordNames.GetAppointmentName(x.AptNum,GetPatientName(x.PatNum),x.AptDateTime,x.PatNum).WithClinic(x.ClinicNum));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Procedure),RecordKind.Procedure,listProcedures,x => x.ProcNum,
				x => RecordNames.GetProcedureName(x.ProcNum,ProcedureCodes.GetStringProcCode(x.CodeNum,doThrowIfMissing:false),Tooth.Display(x.ToothNum),
					GetSurface(x),x.ProcDate,GetPatientName(x.PatNum),x.PatNum).WithClinic(x.ClinicNum));
			Dictionary<long,string> dictTaskTexts=NameTaskTexts(listTasks,funcHide);
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Task),RecordKind.Task,listTasks,x => x.TaskNum,
				x => RecordNames.GetTaskName(x.TaskNum,dictTaskTexts.TryGetValue(x.TaskNum,out string? text) ? text : x.Descript,
					x.ObjectType==TaskObjectType.Patient ? x.KeyNum : 0));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Payment),RecordKind.Payment,listPayments,x => x.PayNum,
				x => RecordNames.GetPaymentName(x.PayNum,GetPatientName(x.PatNum),x.PayAmt,x.PayDate,x.PatNum).WithClinic(x.ClinicNum));
			List<long> listEtransNums=Nums(listRecords,RecordKind.Era);
			if(listEtransNums.Count>0) {
				List<Etrans>? listEtrans=Try(RecordKind.Era,() => Etranss.GetMany(listEtransNums.ToArray()));
				AddEach(recordNameBook,listEtransNums,RecordKind.Era,listEtrans,x => x.EtransNum,
					x => RecordNames.GetEraName(x.EtransNum,x.CarrierNameRaw!="" ? x.CarrierNameRaw : Carriers.GetName(x.CarrierNum),x.DateTimeTrans));
			}
			foreach((RecordKind kind,long num) in listRecords.Where(x => x.kind==RecordKind.Delivery || x.kind==RecordKind.Mailing)) {
				recordNameBook.Add(RecordNames.GetSendingName(kind,num,null));
			}
			ReadProgramKinds(recordNameBook,listRecords,listAdjustments,listStatements,listPayPlans,GetPatientName);
			AddPlain(recordNameBook,listRecords,RecordKind.TaskList,x => TaskLists.GetOne(x)?.Descript);
			AddPlain(recordNameBook,listRecords,RecordKind.Carrier,x => Carriers.GetCarrier(x)?.CarrierName);
			AddPlain(recordNameBook,listRecords,RecordKind.Provider,x => Providers.GetProv(x)?.Abbr);
			AddPlain(recordNameBook,listRecords,RecordKind.User,x => Userods.GetUser(x)?.UserName);
			AddPlain(recordNameBook,listRecords,RecordKind.Clearinghouse,x => Clearinghouses.GetClearinghouse(x)?.Description);
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Supply),RecordKind.Supply,ReadList(listRecords,RecordKind.Supply,x => Supplies.GetMany(x)),x => x.SupplyNum,
				x => RecordNames.GetPlainName(RecordKind.Supply,x.SupplyNum,x.Descript??""));
			AddPlain(recordNameBook,listRecords,RecordKind.InsPlan,x => {
				InsPlan? insPlan=InsPlans.GetPlan(x,null);
				if(insPlan==null) {
					return null;
				}
				string carrier=Carriers.GetName(insPlan.CarrierNum);
				string group=insPlan.GroupName.Trim()=="" ? insPlan.GroupNum.Trim() : insPlan.GroupName.Trim()+(insPlan.GroupNum.Trim()=="" ? "" : " ("+insPlan.GroupNum.Trim()+")");
				return carrier+(group=="" ? "" : ", "+Lans.g("RecordNames","group")+" "+group);
			});
			return recordNameBook;
		}

		///<summary>NAMES-API (record-names.md, section 8): Read, with each record the signed-in user may not see by the permission its window checks,
		///or (NAMES-WITHHELD) in a clinic the user is restricted from, named by its kind alone (RecordNames.HideUnseen), as the OpenPMS API
		///withholds the name of such a record. The screens' reader.</summary>
		public static RecordNameBook ReadAsSeen(IEnumerable<(RecordKind kind,long num)> enumerableRecords) {
			List<(RecordKind kind,long num)> listRecords=enumerableRecords.ToList();
			RecordNameBook? recordNameBookApi=ReadFromApi(listRecords);
			if(recordNameBookApi!=null) {
				return recordNameBookApi;
			}
			List<long>? listClinicNumsSeen=GetClinicNumsSeen(Security.CurUser);
			RecordNameBook Hide(RecordNameBook recordNameBook) {
				return RecordNames.HideUnseen(recordNameBook,x => Security.IsAuthorized(x,suppressMessage:true),listClinicNumsSeen);
			}
			return Hide(ReadCore(listRecords,Hide));
		}

		///<summary>NAMES-2: a task is named by its text's first line, and the records that line mentions in the stored form ("Call patient #2 about
		///claim #456") by their names, one level deep (a task it mentions keeps its words); a record the user may not see keeps its words. Only the
		///tasks whose first line mentions one; a failed read leaves the words.</summary>
		private static Dictionary<long,string> NameTaskTexts(List<Task> listTasks,Func<RecordNameBook,RecordNameBook>? funcHide) {
			Dictionary<long,string> dictTexts=new Dictionary<long,string>();
			List<(long taskNum,string line,List<StoredReference> listReferences)> listLines=new List<(long,string,List<StoredReference>)>();
			foreach(Task task in listTasks) {
				string line=RecordNames.GetFirstLine(task.Descript,int.MaxValue);
				List<StoredReference> listReferences=StoredTextNames.Find(line).Where(x => x.Kind!=RecordKind.Task).ToList();
				if(listReferences.Count>0) {
					listLines.Add((task.TaskNum,line,listReferences));
				}
			}
			if(listLines.Count==0) {
				return dictTexts;
			}
			RecordNameBook recordNameBook=ReadCore(StoredTextNames.GetRecords(listLines.SelectMany(x => x.listReferences)),null);
			if(funcHide!=null) {
				recordNameBook=funcHide(recordNameBook);
			}
			bool isShowingPaymentNums=StoredTextNamer.GetIsShowingPaymentNums();
			foreach((long taskNum,string line,List<StoredReference> listReferences) in listLines) {
				dictTexts[taskNum]=StoredTextNames.Render(line,listReferences,recordNameBook,isShort:true,isShowingPaymentNums).Text;
			}
			return dictTexts;
		}

		///<summary>One procedure, as ReadProcedureTexts has it. Null: it does not exist any more.</summary>
		public static string GetProcedureText(Procedure? procedure) {
			return procedure==null ? Lans.g("RecordNames","a deleted procedure")
				: RecordNames.GetProcedureWhat(ProcedureCodes.GetStringProcCode(procedure.CodeNum,doThrowIfMissing:false),Tooth.Display(procedure.ToothNum),
					GetSurface(procedure),procedure.ProcDate);
		}

		///<summary>The surfaces of a tooth as staff write them; a quadrant (UL), an arch or a sextant as it is stored, which is no surface.</summary>
		private static string GetSurface(Procedure procedure) {
			TreatmentArea treatmentArea=ProcedureCodes.GetFirstOrDefault(x => x.CodeNum==procedure.CodeNum)?.TreatArea??TreatmentArea.Surf;
			return treatmentArea==TreatmentArea.Quad || treatmentArea==TreatmentArea.Arch || treatmentArea==TreatmentArea.Sextant ? procedure.Surf : Tooth.SurfTidyForDisplay(procedure.Surf,procedure.ToothNum);
		}

		///<summary>NAMES-2 (record-names-2.md, section 6.1): procedures by what they are and their date ("D2391 #30 O, 06/30/2026"), for a window that
		///shows one claim's procedures (an ERA); a procedure that is gone, "a deleted procedure"; none when they cannot be read (the window shows the
		///number). dictPatNums takes the patient of each one that is there.</summary>
		public static Dictionary<long,string>? ReadProcedureTexts(IEnumerable<long> enumerableProcNums,Dictionary<long,long>? dictPatNums=null) {
			List<long> listProcNums=enumerableProcNums.Where(x => x>0).Distinct().Take(MaxRecords).ToList();
			Dictionary<long,string> dictTexts=new Dictionary<long,string>();
			if(listProcNums.Count==0) {
				return dictTexts;
			}
			List<Procedure>? listProcedures=Try(RecordKind.Procedure,() => Procedures.GetManyProc(listProcNums,false));
			if(listProcedures==null) {
				return null;
			}
			foreach(long procNum in listProcNums) {
				Procedure? procedure=listProcedures.FirstOrDefault(x => x.ProcNum==procNum);
				dictTexts[procNum]=GetProcedureText(procedure);
				if(procedure!=null && dictPatNums!=null) {
					dictPatNums[procNum]=procedure.PatNum;
				}
			}
			return dictTexts;
		}

		///<summary>NAMES-2 (record-names-2.md, section 6.1): a claim by its date of service and carrier, its number kept, for a window that shows the
		///claim's patient already (Edit Etrans): "06/30/2026, Example Dental Benefits (claim #456)"; a claim that is gone, "a deleted claim (claim
		///#456)"; null when it cannot be read (the window shows the number).</summary>
		public static string? ReadClaimWhat(long claimNum) {
			if(claimNum<=0) {
				return null;
			}
			List<Claim>? listClaims=Try(RecordKind.Claim,() => Claims.GetClaimsFromClaimNums(new List<long> { claimNum }));
			if(listClaims==null) {
				return null;
			}
			Claim? claim=listClaims.FirstOrDefault(x => x.ClaimNum==claimNum);
			if(claim==null) {
				return GetClaimWhatGone(claimNum);
			}
			List<InsPlan> listInsPlans=Try(RecordKind.InsPlan,() => InsPlans.GetPlans(new List<long> { claim.PlanNum }))??new List<InsPlan>();
			InsPlan? insPlan=listInsPlans.FirstOrDefault(x => x.PlanNum==claim.PlanNum);
			return GetClaimWhat(claimNum,claim.DateService,insPlan==null ? "" : Try(RecordKind.Carrier,() => Carriers.GetName(insPlan.CarrierNum))??"");
		}

		///<summary>ReadClaimWhat, of what the OpenPMS API says of the claim (getEtransEdit).</summary>
		public static string GetClaimWhat(long claimNum,DateTime dateService,string carrierName) {
			string reference=RecordReferenceText.Of(RecordKind.Claim,claimNum);
			List<string> listParts=new List<string>();
			if(dateService.Year>1880) {
				listParts.Add(dateService.ToShortDateString());
			}
			if(carrierName.Trim()!="") {
				listParts.Add(carrierName.Trim());
			}
			return listParts.Count==0 ? reference : string.Join(", ",listParts)+" ("+reference+")";
		}

		public static string GetClaimWhatGone(long claimNum) {
			return RecordNames.GetGone(RecordKind.Claim,claimNum).Full+" ("+RecordReferenceText.Of(RecordKind.Claim,claimNum)+")";
		}

		///<summary>NAMES-WITHHELD: the clinics whose records the user sees by name (RecordNames.GetClinicNumsSeen); null, no restriction (clinics off,
		///a user not restricted, or no user signed in, whom the permission check already refuses).</summary>
		public static List<long>? GetClinicNumsSeen(Userod? userod) {
			if(userod==null || !PrefC.HasClinicsEnabled || !userod.ClinicIsRestricted) {
				return null;
			}
			return RecordNames.GetClinicNumsSeen(hasClinicsEnabled:true,isClinicRestricted:true,
				Clinics.GetAllForUserod(userod).Select(x => x.ClinicNum));
		}

		///<summary>A delivery's or a mailing's name with the claim it sends, when the screen knows the claim (an alert's ActionKeys.ClaimNum); not one
		///the OpenPMS API named.</summary>
		public static void NameSendingByClaim(RecordNameBook recordNameBook,RecordKind recordKind,long num,long claimNum) {
			RecordName? recordNameClaim=recordNameBook.Get(RecordKind.Claim,claimNum);
			if(num>0 && recordNameClaim!=null && recordNameBook.Get(recordKind,num)?.IsNamedByApi!=true) {
				recordNameBook.Add(RecordNames.GetSendingName(recordKind,num,recordNameClaim));
			}
		}

		///<summary>NAMES-2 (record-names-2.md, section 3): the names of the program's own kinds: images, mounts, sheets and eForms by their description
		///and date; payment plans, adjustments and statements by their patient; insurance payments by carrier, check, amount and date; clinics by
		///their abbreviation.</summary>
		private static void ReadProgramKinds(RecordNameBook recordNameBook,List<(RecordKind kind,long num)> listRecords,List<Adjustment>? listAdjustments,
			List<Statement>? listStatements,List<PayPlan>? listPayPlans,Func<long,string> funcPatientName)
		{
			if(Nums(listRecords,RecordKind.Image).Count>0) {
				AddEach(recordNameBook,Nums(listRecords,RecordKind.Image),RecordKind.Image,Try(RecordKind.Image,() => Documents.GetByNums(Nums(listRecords,RecordKind.Image))),
					x => x.DocNum,x => RecordNames.GetDescribedName(RecordKind.Image,x.DocNum,x.Description,x.DateCreated,x.PatNum));
			}
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Mount),RecordKind.Mount,
				ReadList(listRecords,RecordKind.Mount,x => x.Select(y => Mounts.GetByNum(y)).Where(y => y!=null).ToList()),
				x => x.MountNum,x => RecordNames.GetDescribedName(RecordKind.Mount,x.MountNum,x.Description,x.DateCreated,x.PatNum));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Sheet),RecordKind.Sheet,ReadList(listRecords,RecordKind.Sheet,x => Sheets.GetSheets(x)),
				x => x.SheetNum,x => RecordNames.GetDescribedName(RecordKind.Sheet,x.SheetNum,x.Description,x.DateTimeSheet,x.PatNum).WithClinic(x.ClinicNum));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.EForm),RecordKind.EForm,
				ReadList(listRecords,RecordKind.EForm,x => x.Select(y => EForms.GetEForm(y)).Where(y => y!=null).ToList()),
				x => x.EFormNum,x => RecordNames.GetDescribedName(RecordKind.EForm,x.EFormNum,x.Description,x.DateTimeShown,x.PatNum));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.InsPayment),RecordKind.InsPayment,
				ReadList(listRecords,RecordKind.InsPayment,x => ClaimPayments.GetByClaimPaymentNums(x)),
				x => x.ClaimPaymentNum,x => RecordNames.GetInsPaymentName(x.ClaimPaymentNum,x.CarrierName,x.CheckNum,x.CheckAmt,x.CheckDate).WithClinic(x.ClinicNum));
			if(Nums(listRecords,RecordKind.Adjustment).Count>0) {
				AddEach(recordNameBook,Nums(listRecords,RecordKind.Adjustment),RecordKind.Adjustment,listAdjustments,x => x.AdjNum,
					x => RecordNames.GetAccountName(RecordKind.Adjustment,x.AdjNum,Defs.GetName(DefCat.AdjTypes,x.AdjType),x.AdjAmt,x.AdjDate,funcPatientName(x.PatNum),x.PatNum)
						.WithClinic(x.ClinicNum));
			}
			if(Nums(listRecords,RecordKind.Statement).Count>0) {
				AddEach(recordNameBook,Nums(listRecords,RecordKind.Statement),RecordKind.Statement,listStatements,x => x.StatementNum,
					x => RecordNames.GetAccountName(RecordKind.Statement,x.StatementNum,"",null,x.DateSent,funcPatientName(x.PatNum),x.PatNum));
			}
			if(Nums(listRecords,RecordKind.PayPlan).Count>0) {
				List<PayPlanCharge>? listPayPlanCharges=Try(RecordKind.PayPlan,() => PayPlanCharges.GetForPayPlans(Nums(listRecords,RecordKind.PayPlan)));
				AddEach(recordNameBook,Nums(listRecords,RecordKind.PayPlan),RecordKind.PayPlan,listPayPlans,x => x.PayPlanNum,
					x => RecordNames.GetAccountName(RecordKind.PayPlan,x.PayPlanNum,"",
						listPayPlanCharges?.Where(y => y.PayPlanNum==x.PayPlanNum && y.ChargeType==PayPlanChargeType.Debit).Sum(y => y.Principal+y.Interest),x.PayPlanDate,funcPatientName(x.PatNum),x.PatNum));
			}
			AddPlain(recordNameBook,listRecords,RecordKind.Clinic,x => {
				Clinic? clinic=Clinics.GetClinic(x);
				return string.IsNullOrWhiteSpace(clinic?.Abbr) ? clinic?.Description : clinic?.Abbr;
			});
		}

		///<summary>NAMES-2: the rows of one kind, read only when the screen names one (an empty list when it names none); null when the read fails,
		///so the kind's texts keep their numbers (AddEach leaves them out of the book).</summary>
		private static List<T>? ReadList<T>(List<(RecordKind kind,long num)> listRecords,RecordKind recordKind,Func<List<long>,List<T>> funcRead) {
			List<long> listNums=Nums(listRecords,recordKind);
			if(listNums.Count==0) {
				return new List<T>();
			}
			return Try(recordKind,() => funcRead(listNums));
		}

		private static List<long> Nums(List<(RecordKind kind,long num)> listRecords,RecordKind recordKind) {
			return listRecords.Where(x => x.kind==recordKind).Select(x => x.num).ToList();
		}

		private static void AddEach<T>(RecordNameBook recordNameBook,List<long> listNums,RecordKind recordKind,List<T>? listRows,Func<T,long> funcNum,
			Func<T,RecordName> funcName)
		{
			if(listRows==null) {
				return;
			}
			foreach(long num in listNums) {
				T row=listRows.FirstOrDefault(x => funcNum(x)==num);
				if(row==null) {
					recordNameBook.Add(RecordNames.GetGone(recordKind,num));
					continue;
				}
				RecordName? recordName=Try(recordKind,() => funcName(row));
				if(recordName!=null) {
					recordNameBook.Add(recordName);
				}
			}
		}

		private static void AddPlain(RecordNameBook recordNameBook,List<(RecordKind kind,long num)> listRecords,RecordKind recordKind,Func<long,string?> funcName) {
			foreach(long num in Nums(listRecords,recordKind)) {
				bool isRead=true;
				string? name=Try(recordKind,() => {
					string? nameRead=funcName(num);
					isRead=nameRead!=null;
					return nameRead??"";
				});
				if(name==null) {
					continue;//the read failed: the number stays
				}
				recordNameBook.Add(isRead ? RecordNames.GetPlainName(recordKind,num,name) : RecordNames.GetGone(recordKind,num));
			}
		}

		private static T? Try<T>(RecordKind recordKind,Func<T> func) where T:class {
			try {
				return func();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a name is never worth a failed screen: the number stays, the kind is logged
				Logger.WriteLine("NAMES: the "+RecordNames.GetKindWord(recordKind)+" names could not be read: "+ex.GetType().Name,"RecordNames");
				return null;
			}
		}
	}
}
