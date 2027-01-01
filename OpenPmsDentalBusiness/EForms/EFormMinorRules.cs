// API-SET-2 (docs/specs/api-practice-settings.md, section 4.1): minors in the form. Two reserved names carry the practice's minor rule in an eForm's
// existing columns, so no schema change: a field whose ConditionalParent is {PatientIsMinor} shows only for a patient younger than the forms
// settings' MinorAge on the day the form is filled (never shown, required or stored for anyone else), and a text field whose ReportableName is
// SignerName or SignerRelationship is used as the signature's signer (compared without regard to case). The designer offers the condition as
// "Patient is a minor" and refuses the reserved name as a field's label, so no field is its parent. Pure logic; nothing here reads the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>Whether the patient a form is filled for is a minor, for the built-in condition "Patient is a minor" (EFormField.PatientMinor).</summary>
	public enum EnumEFormPatientMinor {
		///<summary>Not worked out (no patient, or a form read outside the fill window): a field with the condition shows, as a child whose parent can't
		///be read does in Open Dental. Its answer is stored as it is.</summary>
		NotResolved,
		///<summary>Younger than the minor age on the day the form is filled: the field shows, as a field with no condition.</summary>
		Minor,
		///<summary>Not younger than the minor age, or the birth date is not known: the field and its children are hidden, never required, and their
		///answers are stored empty.</summary>
		NotMinor,
	}

	///<summary>What a text field's answer is used as, from its ReportableName.</summary>
	public enum EnumEFormSignerUse {
		None,
		///<summary>ReportableName SignerName: the signature's signer name.</summary>
		SignerName,
		///<summary>ReportableName SignerRelationship: the signer's relationship to the patient.</summary>
		SignerRelationship,
	}

	///<summary>The reserved names of minors in the form, how the designer shows and checks them, and how a filled form resolves the condition.</summary>
	public static class EFormMinorRules {
		///<summary>The ConditionalParent of a field only a minor's guardian sees. Never a field's label.</summary>
		public const string PatientIsMinor="{PatientIsMinor}";
		///<summary>How the designer names the condition.</summary>
		public const string PatientIsMinorText="Patient is a minor";
		///<summary>The ReportableName of a text field used as the signer's name.</summary>
		public const string SignerName="SignerName";
		///<summary>The ReportableName of a text field used as the signer's relationship to the patient.</summary>
		public const string SignerRelationship="SignerRelationship";
		///<summary>The settings catalog's entry of the minor age (FormsSettings.MinorAge).</summary>
		public const string MinorAgeKey="Forms.MinorAge";
		///<summary>The specification's default minor age, used when the catalog does not answer.</summary>
		public const int MinorAgeDefault=18;
		///<summary>The specification's limits of the minor age.</summary>
		public const int MinorAgeMin=1;
		public const int MinorAgeMax=21;

		#region The condition in the designer
		///<summary>True when a field's ConditionalParent is the built-in condition (exactly the reserved name, as the designer stores it).</summary>
		public static bool IsPatientIsMinor(string? conditionalParent) {
			return string.Equals(conditionalParent,PatientIsMinor,StringComparison.Ordinal);
		}

		///<summary>True when a label is the reserved name (ignoring case and surrounding spaces): no field may have it, so no field is a parent of the
		///built-in condition.</summary>
		public static bool IsReservedLabel(string? label) {
			return string.Equals((label??"").Trim(),PatientIsMinor,StringComparison.OrdinalIgnoreCase);
		}

		///<summary>"" when the label may be used; else why not, for the user.</summary>
		public static string GetLabelProblem(string? label) {
			if(!IsReservedLabel(label)) {
				return "";
			}
			return PatientIsMinor+" is reserved for the built-in condition \""+PatientIsMinorText+"\" and can't be a field's label. Please choose "
				+"another label.";
		}

		///<summary>The text the designer shows for a ConditionalParent: "Patient is a minor" for the built-in condition, else the parent's label.</summary>
		public static string ToParentText(string? conditionalParent) {
			if(IsPatientIsMinor(conditionalParent)) {
				return PatientIsMinorText;
			}
			return conditionalParent??"";
		}

		///<summary>The ConditionalParent to store for the text in the designer's parent box. The reserved name typed in any case is the condition.
		///"Patient is a minor" is the condition when it was picked or loaded as one (isPatientIsMinorChosen), or when no field of the form has that
		///label; a field labelled so keeps Open Dental's meaning when typed by hand. Any other text is a parent's label, as typed.</summary>
		public static string FromParentText(string? text,List<EFormField>? listEFormFields,bool isPatientIsMinorChosen) {
			string textParent=text??"";
			if(IsReservedLabel(textParent)) {
				return PatientIsMinor;
			}
			if(!string.Equals(textParent.Trim(),PatientIsMinorText,StringComparison.OrdinalIgnoreCase)) {
				return textParent;
			}
			if(isPatientIsMinorChosen) {
				return PatientIsMinor;
			}
			if(listEFormFields!=null && listEFormFields.Exists(x => x!=null && !x.IsDeleted && x.ValueLabel==textParent)) {
				return textParent;
			}
			return PatientIsMinor;
		}

		///<summary>True when a parent named this way exists: none, the built-in condition, or a field of the form with exactly that label.</summary>
		public static bool DoesParentExist(string? conditionalParent,List<EFormField> listEFormFields) {
			if(string.IsNullOrEmpty(conditionalParent) || IsPatientIsMinor(conditionalParent)) {
				return true;
			}
			return listEFormFields.Exists(x => x!=null && x.ValueLabel==conditionalParent);
		}

		///<summary>True when the field is shown or hidden by a condition the designer can name: the built-in one, or a field of the form whose label its
		///ConditionalParent names. Used for the designer's "(cnd)" mark.</summary>
		public static bool HasConditionalParent(EFormField eFormField,List<EFormField> listEFormFields) {
			if(eFormField==null || string.IsNullOrEmpty(eFormField.ConditionalParent)) {
				return false;
			}
			if(IsPatientIsMinor(eFormField.ConditionalParent)) {
				return true;
			}
			return listEFormFields.Exists(x => x.ValueLabel==eFormField.ConditionalParent);
		}
		#endregion The condition in the designer

		#region Used as
		///<summary>What a ReportableName makes the field's answer: compared without regard to case or surrounding spaces.</summary>
		public static EnumEFormSignerUse GetUsedAs(string? reportableName) {
			string name=(reportableName??"").Trim();
			if(string.Equals(name,SignerName,StringComparison.OrdinalIgnoreCase)) {
				return EnumEFormSignerUse.SignerName;
			}
			if(string.Equals(name,SignerRelationship,StringComparison.OrdinalIgnoreCase)) {
				return EnumEFormSignerUse.SignerRelationship;
			}
			return EnumEFormSignerUse.None;
		}

		///<summary>The ReportableName "Used as" stores; "" for None.</summary>
		public static string ToReportableName(EnumEFormSignerUse eFormSignerUse) {
			switch(eFormSignerUse) {
				case EnumEFormSignerUse.SignerName:
					return SignerName;
				case EnumEFormSignerUse.SignerRelationship:
					return SignerRelationship;
			}
			return "";
		}

		///<summary>How the text field editor's "Used as" names each choice.</summary>
		public static string GetUsedAsText(EnumEFormSignerUse eFormSignerUse) {
			switch(eFormSignerUse) {
				case EnumEFormSignerUse.SignerName:
					return "Signer's name";
				case EnumEFormSignerUse.SignerRelationship:
					return "Signer's relationship";
			}
			return "None";
		}

		///<summary>The ReportableName to keep when "Used as" changes: a signer's name for a signer choice; for None, the box's text unless it was a
		///signer's name (that one is cleared, so None means none).</summary>
		public static string GetReportableNameForUsedAs(EnumEFormSignerUse eFormSignerUse,string? reportableNameBox) {
			if(eFormSignerUse!=EnumEFormSignerUse.None) {
				return ToReportableName(eFormSignerUse);
			}
			if(GetUsedAs(reportableNameBox)!=EnumEFormSignerUse.None) {
				return "";
			}
			return reportableNameBox??"";
		}

		#endregion Used as

		#region The condition on a filled form
		///<summary>The patient's age in whole years on the date given (the birthday counts on its day; 29 February counts on 1 March in other years).
		///-1 when the birth date is not known (before 1880, as Open Dental keeps an unknown one) or after the date.</summary>
		public static int GetAge(DateTime dateBirth,DateTime dateOn) {
			if(dateBirth.Year<1880 || dateBirth.Date>dateOn.Date) {
				return -1;
			}
			int age=dateOn.Year-dateBirth.Year;
			if(dateOn.Month<dateBirth.Month || (dateOn.Month==dateBirth.Month && dateOn.Day<dateBirth.Day)) {
				age--;
			}
			return age;
		}

		///<summary>Whether the patient is a minor on the day the form is filled: younger than minorAge. A birth date that is not known is not a minor
		///(the API's rule: only a patient known to be younger sees the field).</summary>
		public static EnumEFormPatientMinor Resolve(DateTime dateBirth,DateTime dateFilled,int minorAge) {
			int age=GetAge(dateBirth,dateFilled);
			return Resolve((age,age),minorAge);
		}

		///<summary>The same from the ages that the patient can have on that day (PatientAges.GetOnDay), for a user who may not see the birth date. NotResolved, so the field shows and keeps its answer, when the age
		///is not told, or when the patient may have been younger or not.</summary>
		public static EnumEFormPatientMinor Resolve((int youngest,int oldest)? ages,int minorAge) {
			if(ages==null) {
				return EnumEFormPatientMinor.NotResolved;
			}
			if(ages.Value.oldest<0 || ages.Value.youngest>=minorAge) {
				return EnumEFormPatientMinor.NotMinor;
			}
			return ages.Value.oldest<minorAge ? EnumEFormPatientMinor.Minor : EnumEFormPatientMinor.NotResolved;
		}

		///<summary>True when the answer depends on the minor age (the patient's age is within its limits), so the practice's MinorAge must be read; a
		///patient younger than 1, 21 or older, or with no known birth date, is decided without it.</summary>
		public static bool NeedsMinorAge(DateTime dateBirth,DateTime dateFilled) {
			int age=GetAge(dateBirth,dateFilled);
			return NeedsMinorAge((age,age));
		}

		public static bool NeedsMinorAge((int youngest,int oldest)? ages) {
			return ages!=null && ages.Value.oldest>=MinorAgeMin && ages.Value.youngest<MinorAgeMax;
		}

		///<summary>True when any field of the form has the built-in condition.</summary>
		public static bool HasMinorFields(List<EFormField> listEFormFields) {
			return listEFormFields.Exists(x => x!=null && IsPatientIsMinor(x.ConditionalParent));
		}

		///<summary>Sets the resolved condition on every field of the form (EFormField.PatientMinor), which EFormFields.SetIsHiddenConditFlags reads.</summary>
		public static void SetPatientMinor(List<EFormField> listEFormFields,EnumEFormPatientMinor eFormPatientMinor) {
			foreach(EFormField eFormField in listEFormFields) {
				eFormField.PatientMinor=eFormPatientMinor;
			}
		}

		///<summary>True when the field is hidden by the built-in condition itself: it has the condition and the patient is not a minor.</summary>
		public static bool IsHiddenByMinorRule(EFormField eFormField) {
			return IsPatientIsMinor(eFormField.ConditionalParent) && eFormField.PatientMinor==EnumEFormPatientMinor.NotMinor;
		}

		///<summary>The fields the built-in condition hides for a patient who is not a minor: those with the condition, and their conditional children
		///(and theirs), in form order.</summary>
		public static List<EFormField> GetHiddenByMinorRule(List<EFormField> listEFormFields) {
			HashSet<EFormField> hashSetHidden=new HashSet<EFormField>();
			Queue<EFormField> queue=new Queue<EFormField>();
			foreach(EFormField eFormField in listEFormFields) {
				if(eFormField!=null && IsHiddenByMinorRule(eFormField) && hashSetHidden.Add(eFormField)) {
					queue.Enqueue(eFormField);
				}
			}
			while(queue.Count>0) {
				EFormField eFormFieldParent=queue.Dequeue();
				if(!EFormFieldChildren.CanBeParent(eFormFieldParent)) {
					continue;
				}
				foreach(EFormField eFormFieldChild in EFormFieldChildren.GetChildren(EFormFields.GetLabelEnglish(eFormFieldParent),listEFormFields,eFormFieldParent)) {
					if(hashSetHidden.Add(eFormFieldChild)) {
						queue.Enqueue(eFormFieldChild);
					}
				}
			}
			return listEFormFields.FindAll(x => x!=null && hashSetHidden.Contains(x));
		}

		///<summary>Empties the answers of the fields the built-in condition hides (GetHiddenByMinorRule), so nothing is stored for an adult. Returns how
		///many answers changed.</summary>
		public static int ClearHiddenByMinorRule(List<EFormField> listEFormFields) {
			int count=0;
			foreach(EFormField eFormField in GetHiddenByMinorRule(listEFormFields)) {
				if(!string.IsNullOrEmpty(eFormField.ValueString)) {
					eFormField.ValueString="";
					count++;
				}
			}
			return count;
		}
		#endregion The condition on a filled form

		#region The minor age
		///<summary>The minor age from the forms part of the settings catalog: the value of Forms.MinorAge, else its default, else 18; a value that is
		///not a whole number from 1 to 21 is not used. A part not served (or null) gives 18.</summary>
		public static int GetMinorAge(ApiSettingsSection? apiSettingsSection) {
			if(apiSettingsSection==null || !apiSettingsSection.IsServed) {
				return MinorAgeDefault;
			}
			if(apiSettingsSection.Values.TryGetPropertyValue(MinorAgeKey,out JsonNode? jsonNode) && TryReadAge(jsonNode,out int age)) {
				return age;
			}
			SystemSetting? systemSetting=apiSettingsSection.Entries.FirstOrDefault(x => x!=null && x.Key==MinorAgeKey);
			if(systemSetting?.Default!=null && TryReadAge(systemSetting.Default.Value,out int ageDefault)) {
				return ageDefault;
			}
			return MinorAgeDefault;
		}

		///<summary>Reads the forms part with funcRead (null in tests) and returns its minor age; 18 when it does not
		///answer, with the reason passed to actionLog.</summary>
		public static int ReadMinorAge(Func<string,ApiSettingsSection>? funcRead,Action<string>? actionLog=null) {
			if(funcRead==null) {
				return MinorAgeDefault;
			}
			ApiSettingsSection apiSettingsSection;
			try {
				apiSettingsSection=funcRead(ApiSettingsParts.Forms);
			}
			catch(ApiException ex) {
				actionLog?.Invoke("The forms settings could not be read; the minor age is "+MinorAgeDefault+": "+ex.GetType().Name+" "+ex.Message);
				return MinorAgeDefault;
			}
			if(!apiSettingsSection.IsServed) {
				actionLog?.Invoke("The forms settings are not served; the minor age is "+MinorAgeDefault+": "+apiSettingsSection.NotServedMessage);
			}
			return GetMinorAge(apiSettingsSection);
		}

		private static bool TryReadAge(JsonNode? jsonNode,out int age) {
			age=0;
			if(!(jsonNode is JsonValue jsonValue) || !jsonValue.TryGetValue(out int value)) {
				return false;
			}
			return TryReadAge(value,out age);
		}

		private static bool TryReadAge(JsonElement jsonElement,out int age) {
			age=0;
			if(jsonElement.ValueKind!=JsonValueKind.Number || !jsonElement.TryGetInt32(out int value)) {
				return false;
			}
			return TryReadAge(value,out age);
		}

		private static bool TryReadAge(int value,out int age) {
			age=0;
			if(value<MinorAgeMin || value>MinorAgeMax) {
				return false;
			}
			age=value;
			return true;
		}
		#endregion The minor age
	}
}
