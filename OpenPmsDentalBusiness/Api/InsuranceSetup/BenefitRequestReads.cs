// READS-INS, piece 7 (docs/port-notes/READS-INS.md): what the window of a request for benefits (270) and its answer (271) shows, from the OpenPMS API or from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.PatientsArea;
using DbEtrans=OpenPmsDentalBusiness.Etrans;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public sealed class BenefitRequestData {
		///<summary>From the database the caller's own row, else a row of its own.</summary>
		public DbEtrans Request { get; private set; }=null!;
		///<summary>Whole from the database, where the window masks what the user may not see; from the API as this user may see it.</summary>
		public string RequestText { get; private set; }="";
		///<summary>The version of the request's row for a save of its note. Null: read from the database.</summary>
		public string? ETag { get; private set; }
		///<summary>Null: none yet.</summary>
		public DbEtrans? Answer { get; private set; }
		public string AnswerText { get; private set; }="";
		///<summary>The clearinghouse's own page with the benefits. Empty: none.</summary>
		public string Page { get; private set; }="";
		///<summary>The dates of the coverage that the answer names, as the API reads them; none when it could not read the answer. Null: read from the database, and the window takes them out of the message.</summary>
		public List<DTP271>? SubscriberDates { get; private set; }
		///<summary>Whether the answer has the plan's own group number, as the API compares them. Null: not said, so the window compares.</summary>
		public bool? IsGroupNumMatch { get; private set; }
		public string GroupNum { get; private set; }="";
		public string CarrierName { get; private set; }="";
		///<summary>Whom the request is about. An old one names nobody and was for the subscriber.</summary>
		public string NameLF { get; private set; }="";
		public string NameFL { get; private set; }="";
		public string SubscriberNameFL { get; private set; }="";

		///<summary>Null: the request does not exist any more. Throws ApiException when it is read through the API and there is no answer.</summary>
		public static BenefitRequestData? Read(DbEtrans etrans,long planNum,long patNumSubscriber) {
			Meth.NoCheckMiddleTierRole();
			BenefitRequestData benefitRequestData=new BenefitRequestData();
			if(ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				EtransEditRead? etransEditRead=EtransEditReads.Read(etrans.EtransNum);
				if(etransEditRead==null) {
					return null;
				}
				benefitRequestData.Request=etransEditRead.Etrans.Row;
				benefitRequestData.RequestText=etransEditRead.Etrans.MessageText;
				benefitRequestData.ETag=etransEditRead.Etrans.ETag;
				benefitRequestData.Answer=etransEditRead.Ack?.Row;
				benefitRequestData.AnswerText=etransEditRead.Ack?.MessageText??"";
				benefitRequestData.SubscriberDates=etransEditRead.BenefitAnswer?.SubscriberDates.Select(ToSegment).ToList()??new List<DTP271>();
				benefitRequestData.IsGroupNumMatch=etransEditRead.BenefitAnswer?.IsGroupNumMatch;
				if(benefitRequestData.HasPage()) {
					benefitRequestData.Page=ReadPage(benefitRequestData.Answer!.AckEtransNum);
				}
			}
			else {
				benefitRequestData.Request=etrans;
				benefitRequestData.RequestText=EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum);
				benefitRequestData.Answer=Etranss.GetEtrans(etrans.AckEtransNum);
				benefitRequestData.AnswerText=benefitRequestData.Answer==null ? "" : EtransMessageTexts.GetMessageText(benefitRequestData.Answer.EtransMessageTextNum);
				if(benefitRequestData.HasPage()) {
					DbEtrans? etransPage=Etranss.GetEtrans(benefitRequestData.Answer!.AckEtransNum);
					benefitRequestData.Page=etransPage==null ? "" : EtransMessageTexts.GetMessageText(etransPage.EtransMessageTextNum);
				}
			}
			benefitRequestData.ReadNames(planNum,patNumSubscriber);
			return benefitRequestData;
		}

		///<summary>As the message has it. One without a date has none here either.</summary>
		private static DTP271 ToSegment(EtransBenefitAnswerSubscriberDatesItem item) {
			string ToText(DateOnly? date) => date?.ToString("yyyyMMdd",CultureInfo.InvariantCulture)??"";
			return new DTP271(new X12Segment("DTP*"+item.Qualifier+"*"+(item.DateTo==null ? "D8*"+ToText(item.DateFrom) : "RD8*"+ToText(item.DateFrom)+"-"+ToText(item.DateTo)),new X12Separators()));
		}

		private void ReadNames(long planNum,long patNumSubscriber) {
			DbInsPlan? insPlan=InsuranceLists.GetPlans(new List<long> { planNum }).FirstOrDefault();
			if(insPlan!=null) {
				GroupNum=insPlan.GroupNum;
				CarrierName=Carriers.GetCarrier(insPlan.CarrierNum).CarrierName??"";
			}
			long patNum=Request.PatNum==0 ? patNumSubscriber : Request.PatNum;
			List<DbPatient> listPatients=NamesOfPatients.Get(new[] { patNum,patNumSubscriber });
			NameLF=listPatients.Find(x => x.PatNum==patNum)?.GetNameLF()??"";
			NameFL=listPatients.Find(x => x.PatNum==patNum)?.GetNameFL()??"";
			SubscriberNameFL=listPatients.Find(x => x.PatNum==patNumSubscriber)?.GetNameFL()??"";
		}

		///<summary>Only these two connections send one with the answer.</summary>
		private bool HasPage() {
			EclaimsCommBridge? commBridge=Clearinghouses.GetFirstOrDefault(x => x.ClearinghouseNum==Request.ClearingHouseNum)?.CommBridge;
			return Answer!=null && Answer.AckEtransNum!=0 && (commBridge==EclaimsCommBridge.ClaimConnect || commBridge==EclaimsCommBridge.EDS);
		}

		///<summary>The window prints its own list without the page, so one that this user does not get is none.</summary>
		private static string ReadPage(long etransNum) {
			try {
				return EtransEditReads.Read(etransNum)?.Etrans.MessageText??"";
			}
			catch(ApiException ex) when(ex.Status==403) {
				ApiLog.Write("READS-INS: the clearinghouse's page of a request for benefits: "+ex.ToLogLine());
				return "";
			}
		}
	}
}
