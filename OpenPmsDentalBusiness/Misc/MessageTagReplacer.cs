using System;
using System.Text;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>Replaces the tags in message templates that the office sends itself: manual confirmations and statement emails. These used to be
	///replaced by the tag replacers of Open Dental's hosted automated messaging (AutoComm), which was removed together with the eConnector.</summary>
	public class MessageTagReplacer {
		public const string MONTHLY_CARD_TAG="[monthlyCardsOnFile]";
		public const string NAME_PREF_TAG="[namePref]";
		public const string PATNUM_TAG="[PatNum]";
		public const string CURMONTH_TAG="[currentMonth]";
		///<summary>Tag is replaced by the balance of the associated statement (Statements.GetAmountsForEmail).</summary>
		public const string STATEMENT_BALANCE_TAG="[StatementBalance]";
		///<summary>Tag is replaced by the insurance estimate of the associated statement (Statements.GetAmountsForEmail).</summary>
		public const string STATEMENT_INS_EST_TAG="[StatementInsuranceEst]";
		public const string NAMEFL_NOPREF_TAG="[nameFLnoPref]";
		public const string NAMEF_NOPREF_TAG="[nameFnoPref]";
		///<summary>These tags were replaced by links to Open Dental's hosted patient portal and payment portal, which were removed. A template that
		///still has them gets them replaced with blank text.</summary>
		private static readonly string[] _arrayRemovedUrlTags=new string[] { "[StatementURL]","[StatementShortURL]","[MsgToPayURL]" };

		///<summary>Replaces the patient, provider, office and practice tags. A null clinic uses the practice name and phone.</summary>
		public static string ReplaceCommonTags(string template,string nameF,string namePreferredOrFirst,long provNum,Clinic clinic,EmailType emailType,bool isLast=true) {
			if(string.IsNullOrEmpty(template)) {
				return template;
			}
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append(template);
			ReplaceCommonTags(stringBuilder,nameF,namePreferredOrFirst,provNum,clinic,emailType);
			return ReplaceTags.Finish(stringBuilder.ToString(),isLast);
		}

		///<summary>Replaces the tags of a statement email's subject or body with the information from the patient and statement passed in. emailType is the kind of that
		///text; a subject is plain. isExcludeTransfers: the statement was drawn without income transfers.</summary>
		public static string ReplaceTagsForStatement(string template,Patient patient,Statement statement,EmailType emailType,bool isExcludeTransfers=false) {
			if(string.IsNullOrEmpty(template)) {
				return template;
			}
			Clinic clinic=Clinics.GetClinic(patient.ClinicNum)??Clinics.GetPracticeAsClinicZero();
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append(template);
			ReplaceCommonTags(stringBuilder,patient.FName,patient.GetNameFirstOrPreferred(),patient.PriProv,clinic,emailType);
			if(stringBuilder.ToString().Contains(MONTHLY_CARD_TAG)) {
				ReplaceTags.ReplaceOneTag(stringBuilder,MONTHLY_CARD_TAG,CreditCards.GetMonthlyCardsOnFile(patient.PatNum),emailType);
			}
			ReplaceTags.ReplaceOneTag(stringBuilder,NAME_PREF_TAG,patient.Preferred,emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,PATNUM_TAG,patient.PatNum.ToString(),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,CURMONTH_TAG,DateTime_.Now.ToString("MMMM"),emailType);
			string text=stringBuilder.ToString();
			if(text.Contains(STATEMENT_BALANCE_TAG,StringComparison.OrdinalIgnoreCase) || text.Contains(STATEMENT_INS_EST_TAG,StringComparison.OrdinalIgnoreCase)) {
				Statement statementDb=Statements.GetStatement(statement.StatementNum);//Retrieve the statement from the db to replace balance totals.
				if(statementDb!=null) {
					Statements.GetAmountsForEmail(statementDb,isExcludeTransfers,out double balance,out double insEst);
					ReplaceTags.ReplaceOneTag(stringBuilder,STATEMENT_BALANCE_TAG,balance.ToStringNetFx("0.00"),emailType);
					ReplaceTags.ReplaceOneTag(stringBuilder,STATEMENT_INS_EST_TAG,insEst.ToStringNetFx("0.00"),emailType);
				}
			}
			for(int i=0;i<_arrayRemovedUrlTags.Length;i++) {
				ReplaceTags.ReplaceOneTag(stringBuilder,_arrayRemovedUrlTags[i],"",emailType);
			}
			ReplaceTags.ReplaceOneTag(stringBuilder,NAMEFL_NOPREF_TAG,patient.GetNameFLnoPref(),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,NAMEF_NOPREF_TAG,patient.FName,emailType);
			return ReplaceTags.Finish(stringBuilder.ToString());
		}

		private static void ReplaceCommonTags(StringBuilder stringBuilder,string nameF,string namePreferredOrFirst,long provNum,Clinic clinic,EmailType emailType) {
			ReplaceTags.ReplaceOneTag(stringBuilder,"[NameF]",nameF,emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[NameFL]",nameF,emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[NamePreferredOrFirst]",namePreferredOrFirst,emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[ClinicName]",Clinics.GetOfficeName(clinic),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[ClinicPhone]",Clinics.GetOfficePhone(clinic),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[OfficePhone]",Clinics.GetOfficePhone(clinic),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[OfficeName]",Clinics.GetOfficeName(clinic),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[PracticeName]",PrefC.GetString(PrefName.PracticeTitle),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[PracticePhone]",Clinics.GetOfficePhone(null),emailType);//passing in null will grab us the practice phone and format the phone number
			ReplaceTags.ReplaceOneTag(stringBuilder,"[ProvName]",Providers.GetFormalName(provNum),emailType);
			ReplaceTags.ReplaceOneTag(stringBuilder,"[ProvAbbr]",Providers.GetAbbr(provNum),emailType);
			long clinicNum=0;
			if(clinic!=null) {
				clinicNum=clinic.ClinicNum;
			}
			EmailMessages.ReplaceEmailDisclaimer(stringBuilder,clinicNum,emailType);
		}
	}
}
