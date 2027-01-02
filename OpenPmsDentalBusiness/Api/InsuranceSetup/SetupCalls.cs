// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, 3.9 to 3.13 and S19 to S26): discount plans, the verification list, claim forms, clearinghouses, the blue book
// rules and the insurance lists through the OpenPMS API. The API writes the logs and tells the other computers. A clearinghouse's password is sent only when it
// was typed, and stands in no message or log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbClearinghouse=OpenPmsDentalBusiness.Clearinghouse;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class DiscountPlanCalls {
		private const string LAN="FormDiscountPlanSubEdit";

		///<summary>The patient's discount plan, new or changed, with the discounts of their planned procedures and the kind of their treatment plans. planNote: the
		///plan's own note, null when it was not changed. The key is put into the row. discountPlanSubRead: as the window read it, null for a new one; planNoteRead: the note of the plan that it shows. The API takes
		///no version for this save, so the stored one is read just before it (MergeSub): a moment stays between the two.</summary>
		public static void SaveSub(DiscountPlanSub discountPlanSub,string? planNote,DiscountPlanSub? discountPlanSubRead=null,string? planNoteRead=null) {
			DiscountPlanSub discountPlanSubSaved=InsuranceCalls.FromJson<DiscountPlanSub>(InsuranceCalls.Save<JsonObject>(discountPlanSub,ApiOperations.SaveDiscountPlanSub,
				ToRequest(discountPlanSub,planNote),"",funcToSend:(body,unanswered) => {
					if(discountPlanSubRead==null) {
						CheckNoneYet(discountPlanSub.PatNum,ToRequest(unanswered?.sent));
						return body;
					}
					return MergeSub(discountPlanSub,planNote,discountPlanSubRead,planNoteRead,body,ToRequest(unanswered?.given),ToRequest(unanswered?.sent));
				}),
				ApiOperations.SaveDiscountPlanSub);
			discountPlanSub.DiscountSubNum=discountPlanSubSaved.DiscountSubNum;
			//As it is stored now, with what stayed somebody else's: the Family module shows this row.
			discountPlanSub.DiscountPlanNum=discountPlanSubSaved.DiscountPlanNum;
			discountPlanSub.DateEffective=discountPlanSubSaved.DateEffective;
			discountPlanSub.DateTerm=discountPlanSubSaved.DateTerm;
			discountPlanSub.SubNote=discountPlanSubSaved.SubNote;
			discountPlanSub.IsNew=false;
		}

		private static SaveDiscountPlanSubRequest ToRequest(DiscountPlanSub discountPlanSub,string? planNote) {
			return new SaveDiscountPlanSubRequest { PatNum=discountPlanSub.PatNum,DiscountPlanNum=discountPlanSub.DiscountPlanNum,DateEffective=InsuranceCalls.ToDay(
				discountPlanSub.DateEffective),DateTerm=InsuranceCalls.ToDay(discountPlanSub.DateTerm),SubNote=discountPlanSub.SubNote??"",PlanNote=planNote };
		}

		private static SaveDiscountPlanSubRequest? ToRequest(JsonObject? body) {
			return body?.Deserialize<SaveDiscountPlanSubRequest>(ApiJson.Options);
		}

		///<summary>Before a new one: the API changes the one that the patient has, so the plan that somebody else gave them meanwhile would be written over. requestUnanswered: what this window sent before without an
		///answer: when it is stored, it is this window's own.</summary>
		private static void CheckNoneYet(long patNum,SaveDiscountPlanSubRequest? requestUnanswered) {
			string ToAllText(SaveDiscountPlanSubRequest request) => InsuranceCalls.ToText(request.DiscountPlanNum)+" "+ToTextOfDates(request)+" "+ToTextOfNote(request.SubNote);
			if(ApiRows.List(new DiscountPlanSubFilter { PatNum=patNum }).All(x => requestUnanswered!=null && ToAllText(ToRequest(x,null))==ToAllText(requestUnanswered))) {
				return;
			}
			throw ApiPreconditionFailedException.WithMessage(ApiOperations.SaveDiscountPlanSub.OperationId,"changed_elsewhere","",
				Lans.g(LAN,"Somebody else gave this patient a discount plan while this window was open, so nothing was saved. Close the window to see it."));
		}

		///<summary>What is sent: the plan, its dates and the patient's note each by itself, the two dates as one. What only somebody else changed since the window read it goes as it is stored now. Throws
		///ApiPreconditionFailedException, with nothing sent, when both changed the same to different values, or when it is gone. requestSent: what this window sent before without an answer, and requestGiven what it had
		///then: what is stored as it was sent is this window's own only when it was changed here, else it was taken over from somebody else.</summary>
		private static JsonObject MergeSub(DiscountPlanSub discountPlanSub,string? planNote,DiscountPlanSub discountPlanSubRead,string? planNoteRead,JsonObject body,
			SaveDiscountPlanSubRequest? requestGiven,SaveDiscountPlanSubRequest? requestSent)
		{
			ApiOperation apiOperation=ApiOperations.SaveDiscountPlanSub;
			const string WHAT="discount plan";
			DiscountPlanSubWhole discountPlanSubWhole;
			try {
				discountPlanSubWhole=DiscountPlanSubReads.Get(discountPlanSubRead.DiscountSubNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				throw ApiPreconditionFailedException.WithMessage(apiOperation.OperationId,"changed_elsewhere",ex.RequestId,
					Lans.g(LAN,"Somebody else took this patient off the discount plan while this window was open, so nothing was saved. Close the window."));
			}
			DiscountPlanSub discountPlanSubStored=discountPlanSubWhole.DiscountPlanSub;
			SaveDiscountPlanSubRequest requestStored=ToRequest(discountPlanSubStored,null);
			SaveDiscountPlanSubRequest requestRead=ToRequest(discountPlanSubRead,null);
			SaveDiscountPlanSubRequest requestMine=ToRequest(discountPlanSub,planNote);
			List<string> listChanged=new List<string>();
			string textPlanNow=Lans.g(LAN,"Discount Plan")+(discountPlanSubWhole.DiscountPlan==null ? "" : ": "+string.Format(Lans.g(LAN,"{0} now"),discountPlanSubWhole.DiscountPlan.Description));
			//True when it goes as it is stored now.
			bool IsTheirs(Func<SaveDiscountPlanSubRequest,string> funcGet,string textChanged) {
				string stored=funcGet(requestStored);
				bool isSentFromHere=requestGiven!=null && requestSent!=null && stored==funcGet(requestSent) && funcGet(requestGiven)!=funcGet(requestRead);
				if(stored==funcGet(requestRead) || stored==funcGet(requestMine) || isSentFromHere) {
					return false;
				}
				if(funcGet(requestMine)==funcGet(requestRead)) {
					return true;
				}
				listChanged.Add(textChanged);
				return false;
			}
			bool isPlanTheirs=IsTheirs(x => InsuranceCalls.ToText(x.DiscountPlanNum),textPlanNow);
			bool areDatesTheirs=IsTheirs(ToTextOfDates,Lans.g(LAN,"Effective Dates")+": "+string.Format(Lans.g(LAN,"{0} now, {1} in this window"),ToTextOfDates(requestStored),ToTextOfDates(requestMine)));
			bool isNoteTheirs=IsTheirs(x => ToTextOfNote(x.SubNote),Lans.g(LAN,"Subscriber Note"));
			if(planNote!=null && isPlanTheirs) {//the note was typed for the plan that the window shows
				listChanged.Add(textPlanNow);
			}
			else if(planNote!=null) {
				string noteStored=ToTextOfNote((discountPlanSubStored.DiscountPlanNum==discountPlanSub.DiscountPlanNum ? discountPlanSubWhole.DiscountPlan : ApiRows.Get<DiscountPlan>(discountPlanSub.DiscountPlanNum))?.PlanNote);
				bool isNoteAsKnown=noteStored==ToTextOfNote(planNoteRead) || noteStored==ToTextOfNote(planNote) || (requestSent?.PlanNote!=null && noteStored==ToTextOfNote(requestSent.PlanNote));
				if(!isNoteAsKnown) {
					listChanged.Add(Lans.g(LAN,"Plan Note"));
				}
			}
			if(listChanged.Count>0) {
				throw SetupListCalls.MakeChangedElsewhere(apiOperation,WHAT,listChanged);
			}
			if(!isPlanTheirs && !areDatesTheirs && !isNoteTheirs) {
				return body;
			}
			if(isPlanTheirs) {
				requestMine.DiscountPlanNum=requestStored.DiscountPlanNum;
			}
			if(areDatesTheirs) {
				requestMine.DateEffective=requestStored.DateEffective;
				requestMine.DateTerm=requestStored.DateTerm;
			}
			if(isNoteTheirs) {
				requestMine.SubNote=requestStored.SubNote;
			}
			return InsuranceCalls.ToBody(requestMine);
		}

		///<summary>As the window has them: from, and to when there is an end.</summary>
		private static string ToTextOfDates(SaveDiscountPlanSubRequest request) {
			string ToShown(DateOnly? date) => date==null ? Lans.g(LAN,"none") : date.Value.ToString("d",CultureInfo.CurrentCulture);
			return ToShown(request.DateEffective)+" - "+ToShown(request.DateTerm);
		}

		private static string ToTextOfNote(string? note) {
			return (note??"").Replace("\r\n","\n").TrimEnd();
		}

		///<summary>Takes the patient off the plan. isNoteKept: the subscriber's note, when there is one, becomes a commlog; subNote: the note as it is typed in the window,
		///null for the one stored. Nothing is done for one dropped already.</summary>
		public static void DropSub(long discountSubNum,bool isNoteKept,string? subNote=null) {
			try {
				InsuranceCalls.Save<ApiEmpty>(new object(),ApiOperations.DropDiscountPlanSub,new DropDiscountPlanSubRequest { SaveNote=isNoteKept,SubNote=isNoteKept ? subNote : null },"discount plan",
					pathName:nameof(DiscountPlanSub.DiscountSubNum),key:discountSubNum,
					funcReadETag:() => Rows.ShownRecords.GetETag<DiscountPlanSub>(ApiOperations.DropDiscountPlanSub,"discount plan",discountSubNum));
			}
			catch(ApiException ex) when(ex.Status==404) {
				//The operation that added insurance dropped it.
			}
		}

		///<summary>The patient has a discount plan and insurance: every discount plan of theirs goes, the notes are kept, and the audit trail says that it was automatic.</summary>
		public static void DropForInsurance(long discountSubNum) {
			try {
				InsuranceCalls.Post<ApiEmpty>(ApiOperations.DropDiscountPlanSub,new DropDiscountPlanSubRequest { ForInsurance=true },nameof(DiscountPlanSub.DiscountSubNum),discountSubNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				//The operation that added insurance dropped it.
			}
		}

		public static void Merge(long discountPlanNumInto,long discountPlanNumFrom) {
			InsuranceCalls.SayingWhatIsGone("discount plans",() => InsuranceCalls.Post<JsonObject>(ApiOperations.MergeDiscountPlans,
				new MergeDiscountPlansRequest { FromDiscountPlanNum=discountPlanNumFrom,
					ETags=Rows.ShownRecords.GetETags<DiscountPlan>(ApiOperations.MergeDiscountPlans,"discount plan",new[] { discountPlanNumFrom,discountPlanNumInto }) },nameof(DiscountPlan.DiscountPlanNum),discountPlanNumInto));
		}
	}

	public static class VerifyCalls {
		///<summary>Assigns the verifications, or sets their status or note, together. Null leaves a field as it is; 0 is none.</summary>
		public static void Assign(IEnumerable<InsVerify?> enumerableInsVerifies,long? userNum=null,long? defNum=null,string? note=null) {
			List<long> listInsVerifyNums=enumerableInsVerifies.Where(x => x!=null).Select(x => x!.InsVerifyNum).Distinct().ToList();
			if(listInsVerifyNums.Count==0) {
				return;
			}
			InsuranceCalls.Post<InsVerifyCount>(ApiOperations.AssignInsVerifies,new AssignInsVerifiesRequest { InsVerifyNums=listInsVerifyNums,UserNum=userNum,DefNum=defNum,
				Note=note });
		}

		///<summary>The coverage or the plan's benefits were verified today; a history row keeps who had it, its status and note, and the hours there were for it, counted with
		///the days as they are typed in the list.</summary>
		public static void Verify(InsVerify insVerify,int appointmentScheduledDays,int patientEnrollmentDays,int benefitEligibilityDays) {
			InsuranceCalls.Post<JsonObject>(ApiOperations.VerifyInsVerify,new VerifyInsVerifyRequest { AptNum=SetupListCalls.ToKey(insVerify.AptNum),
				AppointmentScheduledDays=appointmentScheduledDays,PatientEnrollmentDays=patientEnrollmentDays,BenefitEligibilityDays=benefitEligibilityDays },
				nameof(InsVerify.InsVerifyNum),insVerify.InsVerifyNum);
		}

		///<summary>Assignments more than 30 days old go, as opening the list does. It only tidies, so the list opens without it too. How many there were; 0 too when they could not be cleared.</summary>
		public static int ClearExpired() {
			if(!Security.IsAuthorized(EnumPermType.InsuranceVerification,true)) {
				return 0;
			}
			try {
				if(InsuranceCalls.IsRouted()) {
					return InsuranceCalls.Post<InsVerifyCount>(ApiOperations.ClearExpiredInsVerifies,timeout:InsuranceCalls.TimeoutMany).Count;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-INS: expired verifications were not cleared: "+ex.ToLogLine());
			}
			return 0;
		}
	}

	public static class ClaimFormCalls {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetClaimFormWhole,ApiOperations.SaveClaimForm,ApiOperations.DeleteClaimForm,
			nameof(ClaimForm.ClaimFormNum),"claim form");

		///<summary>Saves a form with its fields. claimFormOld: as the window loaded it, null for a new one or when it is not known. The new key is put into the
		///form.</summary>
		public static long Save(ClaimForm claimForm,ClaimForm? claimFormOld,bool isNew=false,bool hasItems=true) {
			claimForm.ClaimFormNum=SetupListsApi.SaveWhole(Whole,claimForm,ToBody(claimForm,isNew,hasItems),claimFormOld==null ? null : ToBody(claimFormOld,false,true));
			return claimForm.ClaimFormNum;
		}

		///<summary>False when a plan or a provider uses it.</summary>
		public static bool Delete(long claimFormNum) {
			try {
				SetupListsApi.DeleteWhole(Whole,claimFormNum);
				return true;
			}
			catch(ApiInUseException) {
				return false;
			}
		}

		private static JsonObject ToBody(ClaimForm claimForm,bool isNew,bool hasItems) {
			return new JsonObject {
				[nameof(ClaimFormSave.ClaimFormNum)]=isNew ? null : SetupListsApi.Key(claimForm.ClaimFormNum),
				[nameof(ClaimFormSave.Description)]=SetupListsApi.Text(claimForm.Description),
				[nameof(ClaimFormSave.IsHidden)]=claimForm.IsHidden,
				[nameof(ClaimFormSave.FontName)]=SetupListsApi.Text(claimForm.FontName),
				[nameof(ClaimFormSave.FontSize)]=SetupListsApi.Number(claimForm.FontSize),
				[nameof(ClaimFormSave.UniqueID)]=SetupListsApi.Text(claimForm.UniqueID),
				[nameof(ClaimFormSave.PrintImages)]=claimForm.PrintImages,
				[nameof(ClaimFormSave.OffsetX)]=claimForm.OffsetX,
				[nameof(ClaimFormSave.OffsetY)]=claimForm.OffsetY,
				[nameof(ClaimFormSave.Width)]=claimForm.Width,
				[nameof(ClaimFormSave.Height)]=claimForm.Height,
				[nameof(ClaimFormSave.Items)]=SetupListsApi.Rows(hasItems ? claimForm.Items : new List<ClaimFormItem>(),x => new JsonObject {
					[nameof(ClaimFormItemSave.ClaimFormItemNum)]=isNew ? null : SetupListsApi.Key(x.ClaimFormItemNum),
					[nameof(ClaimFormItemSave.ImageFileName)]=SetupListsApi.Text(x.ImageFileName),
					[nameof(ClaimFormItemSave.FieldName)]=SetupListsApi.Text(x.FieldName),
					[nameof(ClaimFormItemSave.FormatString)]=SetupListsApi.Text(x.FormatString),
					[nameof(ClaimFormItemSave.XPos)]=SetupListsApi.Number(x.XPos),
					[nameof(ClaimFormItemSave.YPos)]=SetupListsApi.Number(x.YPos),
					[nameof(ClaimFormItemSave.Width)]=SetupListsApi.Number(x.Width),
					[nameof(ClaimFormItemSave.Height)]=SetupListsApi.Number(x.Height),
				}),
			};
		}

		public static long Reassign(long claimFormNumFrom,long claimFormNumTo) {
			return InsuranceCalls.Post<ClaimFormReassigned>(ApiOperations.ReassignClaimForm,new ReassignClaimFormRequest { ToClaimFormNum=claimFormNumTo },
				nameof(ClaimForm.ClaimFormNum),claimFormNumFrom,InsuranceCalls.TimeoutMany).PlanCount;
		}
	}

	public static class ClearinghouseCalls {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetClearinghouseEdit,ApiOperations.SaveClearinghouse,ApiOperations.DeleteClearinghouse,
			nameof(DbClearinghouse.ClearinghouseNum),"clearinghouse",typeLeftOut:typeof(DbClearinghouse));
		///<summary>In a row of GetEdit: a password is stored, and no answer has it. The same for ISA02, ISA04 and LocationID where the answer says only that there is one. Such a row is saved through the API
		///only, where it means "as it is": nothing is sent. Never shown, never stored.</summary>
		public const string PasswordNotTold="\u0001";
		public const string CodeNeededAgain="secret_needed_again";
		private const string LAN="FormClearinghouseEdit";
		private const int ROWS_OF_PAGE=1000;

		///<summary>Whether Edit Clearinghouse is read through the API: only when it is saved there too, since a row without its password must not go to the database.</summary>
		public static bool IsReadOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup) && InsuranceCalls.IsOn();
		}

		///<summary>READS-SETUP: the clinics' rows, with what the list of clearinghouses shows of them: whose they are, and ExportPath. Throws ApiException.</summary>
		internal static List<DbClearinghouse> GetClinicRows() {
			List<DbClearinghouse> listClearinghouses=new List<DbClearinghouse>();
			for(int offset=0;;offset+=ROWS_OF_PAGE) {
				JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.ListClearinghouses) { Query=new[] { KeyValuePair.Create("Limit",ROWS_OF_PAGE.ToString(CultureInfo.InvariantCulture)),
					KeyValuePair.Create("Offset",offset.ToString(CultureInfo.InvariantCulture)) } }).Value!;
				JsonArray jsonArray=(jsonObject["Items"] as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListClearinghouses.OperationId,"Items");
				foreach(JsonNode? jsonNode in jsonArray) {
					JsonObject row=(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListClearinghouses.OperationId,"a row");
					DbClearinghouse clearinghouse=new DbClearinghouse { ClearinghouseNum=GetValue<long>(row,nameof(DbClearinghouse.ClearinghouseNum),ApiOperations.ListClearinghouses),ClinicNum=(long?)row[nameof(DbClearinghouse.ClinicNum)]??0,
						HqClearinghouseNum=(long?)row[nameof(DbClearinghouse.HqClearinghouseNum)]??0,ExportPath=GetText(row,nameof(DbClearinghouse.ExportPath),ApiOperations.ListClearinghouses) };
					if(clearinghouse.ClinicNum!=0) {
						listClearinghouses.Add(clearinghouse);
					}
				}
				if(jsonArray.Count<ROWS_OF_PAGE) {
					return listClearinghouses;
				}
			}
		}

		///<summary>READS-SETUP: what a clinic has of its own for one clearinghouse, or null. Any signed-in user may ask: it is without the sign-in and what else only a send or a request needs, as the
		///practice's row in memory is (Clearinghouse.IsKnown). Throws ApiException.</summary>
		public static DbClearinghouse? GetClinicRow(long clearinghouseNumHq,long clinicNum) {
			ApiOperation apiOperation=ApiOperations.ListClearinghouses;
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) { Query=new[] {
				KeyValuePair.Create(nameof(DbClearinghouse.HqClearinghouseNum),clearinghouseNumHq.ToString(CultureInfo.InvariantCulture)),
				KeyValuePair.Create(nameof(DbClearinghouse.ClinicNum),clinicNum.ToString(CultureInfo.InvariantCulture)) } }).Value!;
			JsonArray jsonArray=(jsonObject["Items"] as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			return jsonArray.Select(x => (DbClearinghouse)ApiRowValues.FromRead(ApiReferenceLists.Get("Clearinghouses").Table,(x as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a row"),
				apiOperation.OperationId)).OrderBy(x => x.ClearinghouseNum).FirstOrDefault();//a clinic can have several rows from long ago; they are alike
		}

		///<summary>READS-SETUP: the practice's row with those of its clinics, as Edit Clearinghouse shows them. Throws ApiException.</summary>
		public static (DbClearinghouse clearinghouseHq,List<DbClearinghouse> listClinics) GetEdit(long clearinghouseNum) {
			ApiOperation apiOperation=ApiOperations.GetClearinghouseEdit;
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(new ApiCall(apiOperation) {
				PathValues=new Dictionary<string,long> { [nameof(DbClearinghouse.ClearinghouseNum)]=clearinghouseNum } }).Value!;
			DbClearinghouse clearinghouseHq=FromShared(jsonObject,apiOperation);
			(clearinghouseHq.ClearinghouseNum,clearinghouseHq.HqClearinghouseNum)=(clearinghouseNum,clearinghouseNum);
			clearinghouseHq.Description=GetText(jsonObject,nameof(DbClearinghouse.Description),apiOperation);
			clearinghouseHq.Payors=GetText(jsonObject,nameof(DbClearinghouse.Payors),apiOperation);
			clearinghouseHq.Eformat=GetEnum<ElectronicClaimFormat>(jsonObject,nameof(DbClearinghouse.Eformat),apiOperation);
			clearinghouseHq.CommBridge=GetEnum<EclaimsCommBridge>(jsonObject,nameof(DbClearinghouse.CommBridge),apiOperation);
			clearinghouseHq.ModemPort=(byte)GetValue<int>(jsonObject,nameof(DbClearinghouse.ModemPort),apiOperation);
			clearinghouseHq.ISA02=GetTextOrMark(jsonObject,nameof(DbClearinghouse.ISA02),nameof(ClearinghouseEdit.HasISA02),apiOperation);
			clearinghouseHq.ISA04=GetTextOrMark(jsonObject,nameof(DbClearinghouse.ISA04),nameof(ClearinghouseEdit.HasISA04),apiOperation);
			clearinghouseHq.ISA05=GetText(jsonObject,nameof(DbClearinghouse.ISA05),apiOperation);
			clearinghouseHq.ISA07=GetText(jsonObject,nameof(DbClearinghouse.ISA07),apiOperation);
			clearinghouseHq.ISA08=GetText(jsonObject,nameof(DbClearinghouse.ISA08),apiOperation);
			clearinghouseHq.ISA15=GetText(jsonObject,nameof(DbClearinghouse.ISA15),apiOperation);
			clearinghouseHq.GS03=GetText(jsonObject,nameof(DbClearinghouse.GS03),apiOperation);
			clearinghouseHq.SeparatorData=GetText(jsonObject,nameof(DbClearinghouse.SeparatorData),apiOperation);
			clearinghouseHq.ISA16=GetText(jsonObject,nameof(DbClearinghouse.ISA16),apiOperation);
			clearinghouseHq.SeparatorSegment=GetText(jsonObject,nameof(DbClearinghouse.SeparatorSegment),apiOperation);
			List<DbClearinghouse> listClinics=new List<DbClearinghouse>();
			foreach(JsonNode? jsonNode in (jsonObject[nameof(ClearinghouseEdit.Clinics)] as JsonArray)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(ClearinghouseEdit.Clinics))) {
				JsonObject row=(jsonNode as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a row");
				DbClearinghouse clearinghouse=FromShared(row,apiOperation);
				(clearinghouse.ClinicNum,clearinghouse.HqClearinghouseNum)=(GetValue<long>(row,nameof(DbClearinghouse.ClinicNum),apiOperation),clearinghouseNum);
				listClinics.Add(clearinghouse);
			}
			return (clearinghouseHq,listClinics);
		}

		///<summary>What ToShared sends, the other way.</summary>
		private static DbClearinghouse FromShared(JsonObject jsonObject,ApiOperation apiOperation) {
			return new DbClearinghouse {
				Password=GetValue<bool>(jsonObject,nameof(ClearinghouseEdit.HasPassword),apiOperation) ? PasswordNotTold : "",
				LoginID=GetText(jsonObject,nameof(DbClearinghouse.LoginID),apiOperation),
				ExportPath=GetText(jsonObject,nameof(DbClearinghouse.ExportPath),apiOperation),
				ResponsePath=GetText(jsonObject,nameof(DbClearinghouse.ResponsePath),apiOperation),
				ClientProgram=GetText(jsonObject,nameof(DbClearinghouse.ClientProgram),apiOperation),
				LocationID=GetTextOrMark(jsonObject,nameof(DbClearinghouse.LocationID),nameof(ClearinghouseEdit.HasLocationID),apiOperation),
				SenderTIN=GetText(jsonObject,nameof(DbClearinghouse.SenderTIN),apiOperation),
				SenderName=GetText(jsonObject,nameof(DbClearinghouse.SenderName),apiOperation),
				SenderTelephone=GetText(jsonObject,nameof(DbClearinghouse.SenderTelephone),apiOperation),
				IsClaimExportAllowed=GetValue<bool>(jsonObject,nameof(DbClearinghouse.IsClaimExportAllowed),apiOperation),
				IsEraDownloadAllowed=GetEnum<EraBehaviors>(jsonObject,nameof(DbClearinghouse.IsEraDownloadAllowed),apiOperation),
				IsAttachmentSendAllowed=GetValue<bool>(jsonObject,nameof(DbClearinghouse.IsAttachmentSendAllowed),apiOperation),
				EnableXConnect=GetValue<bool>(jsonObject,nameof(DbClearinghouse.EnableXConnect),apiOperation),
			};
		}

		///<summary>What is missing is not empty: the save would clear it.</summary>
		private static T GetValue<T>(JsonObject jsonObject,string name,ApiOperation apiOperation) {
			T value=default!;
			return jsonObject[name] is JsonValue jsonValue && jsonValue.TryGetValue(out value!) ? value : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name);
		}

		private static string GetText(JsonObject jsonObject,string name,ApiOperation apiOperation) {
			return jsonObject.ContainsKey(name) && jsonObject[name]==null ? "" : GetValue<string>(jsonObject,name,apiOperation);//the older columns can be null
		}

		///<summary>The text, or the mark for one that is stored and not told.</summary>
		private static string GetTextOrMark(JsonObject jsonObject,string name,string nameHas,ApiOperation apiOperation) {
			return jsonObject.ContainsKey(name) ? GetText(jsonObject,name,apiOperation) : GetValue<bool>(jsonObject,nameHas,apiOperation) ? PasswordNotTold : "";
		}

		private static T GetEnum<T>(JsonObject jsonObject,string name,ApiOperation apiOperation) where T:struct,Enum {
			return SetupListCalls.ToEnum<T>(GetText(jsonObject,name,apiOperation),apiOperation.OperationId,name);
		}

		///<summary>What the password box, or that of another value that can come without its text, shows of a row's: nothing for one that was not told.</summary>
		public static string GetPasswordShown(string? password) {
			return password==PasswordNotTold ? "" : password??"";
		}

		///<summary>The password of a row after Edit Clearinghouse, or its ISA02, ISA04 or LocationID: what was typed. A clinic's that is the practice's is blank, so that it follows the practice's later. A box left blank keeps a password that was
		///not told, unless staff said that it goes (isCleared).</summary>
		public static string GetPasswordEntered(string typed,string? passwordOfRow,string? passwordOfPractice,bool isClinic,bool isCleared) {
			if(typed=="" && passwordOfRow==PasswordNotTold && !isCleared) {
				return PasswordNotTold;
			}
			return isClinic && typed==(passwordOfPractice??"") ? "" : typed;
		}

		///<summary>Saves the practice's row with those of its clinics. The passwords are the readable ones the window shows, and one goes with the save only when it is
		///another than it was. The key is put into the rows. A clinic with several rows, from long ago, is sent once: the API keeps them alike.</summary>
		public static void Save(DbClearinghouse clearinghouseHq,DbClearinghouse clearinghouseHqOld,List<DbClearinghouse> listClinics,List<DbClearinghouse> listClinicsOld,bool isNew) {
			JsonObject jsonObjectOld=ToBody(clearinghouseHqOld,listClinicsOld);
			JsonObject jsonObject=ToBody(clearinghouseHq,listClinics);
			TakeOutMarks(jsonObjectOld);
			TakeOutMarks(jsonObject);
			AddPassword(jsonObject,clearinghouseHq,isNew ? null : clearinghouseHqOld);
			foreach(JsonNode? jsonNode in jsonObject[nameof(ClearinghouseSave.Clinics)]!.AsArray()) {
				long clinicNum=(long)jsonNode![nameof(DbClearinghouse.ClinicNum)]!;
				AddPassword(jsonNode.AsObject(),listClinics.First(x => x.ClinicNum==clinicNum),listClinicsOld.FirstOrDefault(x => x.ClinicNum==clinicNum));
			}
			if(isNew) {
				jsonObject[nameof(ClearinghouseSave.ClearinghouseNum)]=null;
			}
			clearinghouseHq.ClearinghouseNum=SetupListsApi.SaveWhole(Whole,clearinghouseHq,jsonObject,isNew ? null : jsonObjectOld);
			clearinghouseHq.HqClearinghouseNum=clearinghouseHq.ClearinghouseNum;
			listClinics.ForEach(x => x.HqClearinghouseNum=clearinghouseHq.ClearinghouseNum);
		}

		///<summary>What is stored and was not told stays as it is: it is neither sent nor compared.</summary>
		private static void TakeOutMarks(JsonObject jsonObject) {
			foreach(string name in new[] { nameof(ClearinghouseSave.ISA02),nameof(ClearinghouseSave.ISA04),nameof(ClearinghouseSave.LocationID) }) {
				if(jsonObject[name] is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) && text==PasswordNotTold) {
					jsonObject.Remove(name);
				}
			}
			foreach(JsonObject jsonObjectClinic in (jsonObject[nameof(ClearinghouseSave.Clinics)] as JsonArray??new JsonArray()).OfType<JsonObject>()) {
				TakeOutMarks(jsonObjectClinic);
			}
		}

		///<summary>What the save asks to be entered again because the clearinghouse was changed to another connection, one line for each value; "" for any other refusal, and for one that names no value. The API names the practice's
		///by the field, a clinic's by the field and the clinic's number. funcIsClinicOpen: whether the user may work in the clinic; funcGetClinic: its name.</summary>
		public static string GetTextNeededAgain(ApiException apiException,string locationName,Func<long,bool> funcIsClinicOpen,Func<long,string> funcGetClinic) {
			if(apiException.Code!=CodeNeededAgain) {
				return "";
			}
			List<string> listLines=new List<string>();
			bool isOtherClinic=false;
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				string[] arrayParts=apiFieldError.Field.Split('.');
				string line=arrayParts[0]==nameof(ClearinghouseSave.Password) ? Lans.g(LAN,"Password") : arrayParts[0]==nameof(ClearinghouseSave.LocationID) ? locationName : arrayParts[0];
				if(arrayParts.Length==2 && long.TryParse(arrayParts[1],NumberStyles.None,CultureInfo.InvariantCulture,out long clinicNum) && clinicNum!=0) {
					bool isOpen=funcIsClinicOpen(clinicNum);
					isOtherClinic|=!isOpen;
					line+=", "+(isOpen ? funcGetClinic(clinicNum) : Lans.g(LAN,"a clinic that you can't open"));
				}
				if(!listLines.Contains(line)) {
					listLines.Add(line);
				}
			}
			if(listLines.Count==0) {
				return "";
			}
			return Lans.g(LAN,"Nothing was saved. Another connection was chosen, so what is stored for the one before is not used for it. Enter again, or clear:")+"\r\n"+string.Join("\r\n",listLines.Select(x => "- "+x))
				+(isOtherClinic ? "\r\n\r\n"+Lans.g(LAN,"Somebody who works in all clinics has to make this change.") : "");
		}

		private static void AddPassword(JsonObject jsonObject,DbClearinghouse clearinghouse,DbClearinghouse? clearinghouseOld) {
			if((clearinghouse.Password??"")!=(clearinghouseOld?.Password??"")) {
				jsonObject[nameof(ClearinghouseSave.Password)]=clearinghouse.Password??"";
			}
		}

		public static void Delete(long clearinghouseNum) {
			SetupListsApi.DeleteWhole(Whole,clearinghouseNum);
		}

		///<summary>Everything but the passwords, which no answer has either.</summary>
		private static JsonObject ToBody(DbClearinghouse clearinghouse,List<DbClearinghouse> listClinics) {
			JsonObject jsonObject=ToShared(clearinghouse,nameof(ClearinghouseSave.ClearinghouseNum),clearinghouse.ClearinghouseNum);
			jsonObject[nameof(ClearinghouseSave.Description)]=SetupListsApi.Text(clearinghouse.Description);
			jsonObject[nameof(ClearinghouseSave.Payors)]=SetupListsApi.Text(clearinghouse.Payors);
			jsonObject[nameof(ClearinghouseSave.Eformat)]=SetupListsApi.Name(clearinghouse.Eformat);
			jsonObject[nameof(ClearinghouseSave.CommBridge)]=SetupListsApi.Name(clearinghouse.CommBridge);
			jsonObject[nameof(ClearinghouseSave.ModemPort)]=clearinghouse.ModemPort;
			foreach((string name,string? text) in new[] { (nameof(ClearinghouseSave.ISA02),clearinghouse.ISA02),(nameof(ClearinghouseSave.ISA04),clearinghouse.ISA04),
				(nameof(ClearinghouseSave.ISA05),clearinghouse.ISA05),(nameof(ClearinghouseSave.ISA07),clearinghouse.ISA07),(nameof(ClearinghouseSave.ISA08),clearinghouse.ISA08),
				(nameof(ClearinghouseSave.ISA15),clearinghouse.ISA15),(nameof(ClearinghouseSave.GS03),clearinghouse.GS03),
				(nameof(ClearinghouseSave.SeparatorData),clearinghouse.SeparatorData),(nameof(ClearinghouseSave.ISA16),clearinghouse.ISA16),
				(nameof(ClearinghouseSave.SeparatorSegment),clearinghouse.SeparatorSegment) })
			{
				jsonObject[name]=SetupListsApi.Text(text);
			}
			jsonObject[nameof(ClearinghouseSave.Clinics)]=SetupListsApi.Rows(listClinics.GroupBy(x => x.ClinicNum).Select(x => x.First()),
				x => ToShared(x,nameof(ClearinghouseSaveClinicsItem.ClinicNum),x.ClinicNum));
			return jsonObject;
		}

		///<summary>What a clinic can have of its own.</summary>
		private static JsonObject ToShared(DbClearinghouse clearinghouse,string nameKey,long key) {
			return new JsonObject {
				[nameKey]=SetupListsApi.Key(key),
				[nameof(ClearinghouseSave.LoginID)]=SetupListsApi.Text(clearinghouse.LoginID),
				[nameof(ClearinghouseSave.ExportPath)]=SetupListsApi.Text(clearinghouse.ExportPath),
				[nameof(ClearinghouseSave.ResponsePath)]=SetupListsApi.Text(clearinghouse.ResponsePath),
				[nameof(ClearinghouseSave.ClientProgram)]=SetupListsApi.Text(clearinghouse.ClientProgram),
				[nameof(ClearinghouseSave.LocationID)]=SetupListsApi.Text(clearinghouse.LocationID),
				[nameof(ClearinghouseSave.SenderTIN)]=SetupListsApi.Text(clearinghouse.SenderTIN),
				[nameof(ClearinghouseSave.SenderName)]=SetupListsApi.Text(clearinghouse.SenderName),
				[nameof(ClearinghouseSave.SenderTelephone)]=SetupListsApi.Text(clearinghouse.SenderTelephone),
				[nameof(ClearinghouseSave.IsClaimExportAllowed)]=clearinghouse.IsClaimExportAllowed,
				[nameof(ClearinghouseSave.IsEraDownloadAllowed)]=SetupListsApi.Name(clearinghouse.IsEraDownloadAllowed),
				[nameof(ClearinghouseSave.IsAttachmentSendAllowed)]=clearinghouse.IsAttachmentSendAllowed,
				[nameof(ClearinghouseSave.EnableXConnect)]=clearinghouse.EnableXConnect,
			};
		}
	}

	///<summary>The Insurance Blue Book window's settings, saved with its rules.</summary>
	public sealed class BlueBookSettings {
		public AllowedFeeSchedsAutomate AllowedFeeSchedsAutomate;
		public int UcrFeePercent;
		public bool IsPlanNumUsed;
		public int AllowedFeeMethod;
		public InsBlueBookAnonShareEnable AnonShareEnable;
		///<summary>Make the out of network fee schedules that are missing, which the user agreed to.</summary>
		public bool IsGenerating;
	}

	public static class InsuranceListCalls {
		///<summary>The blue book's settings and its rules in their order, as they are saved. A window keeps this of what it showed.</summary>
		public static JsonObject ToBody(BlueBookSettings blueBookSettings,IEnumerable<InsBlueBookRule> enumerableRules) {
			return new JsonObject {
				[nameof(SaveInsBlueBookRulesRequest.Rules)]=new JsonArray(enumerableRules.Select(x => (JsonNode?)new JsonObject {
					[nameof(InsBlueBookRule.InsBlueBookRuleNum)]=x.InsBlueBookRuleNum,[nameof(InsBlueBookRule.LimitType)]=x.LimitType.ToString(),[nameof(InsBlueBookRule.LimitValue)]=x.LimitValue }).ToArray()),
				[nameof(SaveInsBlueBookRulesRequest.AllowedFeeSchedsAutomate)]=blueBookSettings.AllowedFeeSchedsAutomate.ToString(),
				[nameof(SaveInsBlueBookRulesRequest.InsBlueBookUcrFeePercent)]=blueBookSettings.UcrFeePercent,
				[nameof(SaveInsBlueBookRulesRequest.InsBlueBookUsePlanNumOverride)]=blueBookSettings.IsPlanNumUsed,
				[nameof(SaveInsBlueBookRulesRequest.InsBlueBookAllowedFeeMethod)]=blueBookSettings.AllowedFeeMethod,
				[nameof(SaveInsBlueBookRulesRequest.InsBlueBookAnonShareEnable)]=blueBookSettings.AnonShareEnable.ToString(),
				[nameof(SaveInsBlueBookRulesRequest.GenerateAllowedFeeScheds)]=blueBookSettings.IsGenerating };
		}

		///<summary>As the preferences in memory have them.</summary>
		public static BlueBookSettings GetBlueBookSettings() {
			return new BlueBookSettings { AllowedFeeSchedsAutomate=(AllowedFeeSchedsAutomate)PrefC.GetInt(PrefName.AllowedFeeSchedsAutomate),UcrFeePercent=PrefC.GetInt(PrefName.InsBlueBookUcrFeePercent),
				IsPlanNumUsed=PrefC.GetBool(PrefName.InsBlueBookUsePlanNumOverride),AllowedFeeMethod=PrefC.GetInt(PrefName.InsBlueBookAllowedFeeMethod),
				AnonShareEnable=PrefC.GetEnum<InsBlueBookAnonShareEnable>(PrefName.InsBlueBookAnonShareEnable) };
		}

		///<summary>What is stored now, read again.</summary>
		public static JsonObject ReadBlueBook() {
			Prefs.RefreshCache();
			return ToBody(GetBlueBookSettings(),InsBlueBookRules.GetAll().OrderBy(x => x.ItemOrder));
		}

		///<summary>Saves the blue book's settings and its rules in their order. bodyShown: the same as the window opened it (ToBody); what somebody else changed beside it stays. funcReadStored: ReadBlueBook.
		///Returns the number of plans that got an out of network schedule.</summary>
		public static long SaveBlueBook(object saved,BlueBookSettings blueBookSettings,IEnumerable<InsBlueBookRule> enumerableRules,JsonObject bodyShown,Func<JsonObject> funcReadStored) {
			long countPlans=0;
			ChangedWhole.Save(ApiOperations.SaveInsBlueBookRules,"blue book",ToBody(blueBookSettings,enumerableRules),bodyShown,funcReadStored,
				x => countPlans=InsuranceCalls.Save<InsBlueBookSaved>(saved,ApiOperations.SaveInsBlueBookRules,x,"",timeout:InsuranceCalls.TimeoutMany).PlanCount??0);
			return countPlans;
		}

		///<summary>Two categories trade their places; a category's place is its index in the list.</summary>
		public static void SwapCovCats(long covCatNum1,int place1,long covCatNum2,int place2) {
			SetupListsApi.SetPlaces(ApiOperations.ReorderCovCats,nameof(CovCat.CovCatNum),nameof(CovCat.CovOrder),
				new List<(long,int)> { (covCatNum1,place2),(covCatNum2,place1) });
		}

		///<summary>The categories' spans and order as they are at first.</summary>
		public static void ResetCovCats() {
			InsuranceCalls.Post<ApiEmpty>(ApiOperations.ResetCovCats);
		}

		///<summary>Numbers the filing codes in this order; only those that move are sent.</summary>
		public static void SetFilingCodeOrder(IReadOnlyList<InsFilingCode> listInsFilingCodes) {
			SetupListsApi.Reorder(ApiOperations.ReorderInsFilingCodes,nameof(InsFilingCode.InsFilingCodeNum),nameof(InsFilingCode.ItemOrder),listInsFilingCodes,
				x => x.InsFilingCodeNum,x => x.ItemOrder,(x,place) => x.ItemOrder=place);
		}

		///<summary>The payer list of a connection ("ClaimConnect", "EDS"): new payers are added, the others' attributes brought up to date.</summary>
		public static void UpsertElectIDs(string source,IEnumerable<UpsertElectIDsRequestPayersItem> enumerablePayers) {
			List<UpsertElectIDsRequestPayersItem> listPayers=enumerablePayers.ToList();
			if(listPayers.Count>0) {
				InsuranceCalls.Post<ElectIDsUpserted>(ApiOperations.UpsertElectIDs,new UpsertElectIDsRequest { Source=source,Payers=listPayers },
					timeout:InsuranceCalls.TimeoutMany);
			}
		}

		///<summary>Marks a clearinghouse payer's IDs as Medicaid, or not. Returns whether anything changed.</summary>
		public static bool MarkMedicaid(long payerNum,IEnumerable<string> enumerablePayerIds,string payerName,bool isMedicaid) {
			JsonObject jsonObject=InsuranceCalls.Post<JsonObject>(ApiOperations.MarkElectIDsMedicaid,new JsonObject { ["PayerNum"]=payerNum,
				["PayerIds"]=new JsonArray(enumerablePayerIds.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),["PayerName"]=payerName,["IsMedicaid"]=isMedicaid });
			return SetupListsApi.GetLong(jsonObject["Created"])+SetupListsApi.GetLong(jsonObject["Updated"])>0;
		}
	}
}
