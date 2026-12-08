// API-SET-2 (docs/specs/api-practice-settings.md, section 4.1): minors in the form, without a database. The built-in condition {PatientIsMinor}
// never matches a field's label, the designer refuses it as a label, the condition resolves for a minor, an adult, an unknown birth date and a
// birthday on the day filled, its children hide with it, required and stored answers follow, "Used as" round-trips (any case), and the minor age
// comes from the forms settings' catalog entry or the specification's default. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace EFormTests {
	[TestClass]
	public class EFormMinorTests {
		private static readonly DateTime _dateFilled=new DateTime(2026,12,8);

		private static EFormField Field(EnumEFormFieldType fieldType,string label,string value="",string conditionalParent="",string conditionalValue="") {
			EFormField eFormField=new EFormField();
			eFormField.FieldType=fieldType;
			eFormField.ValueLabel=label;
			eFormField.ValueString=value;
			eFormField.ConditionalParent=conditionalParent;
			eFormField.ConditionalValue=conditionalValue;
			return eFormField;
		}

		///<summary>A consent form: an ordinary question, a part only a minor's guardian sees (a check box with its own child, the guardian's name used
		///as the signer's, required), and an ordinary child of the question.</summary>
		private static List<EFormField> GetForm() {
			return new List<EFormField> {
				Field(EnumEFormFieldType.CheckBox,"Has allergies","X"),
				Field(EnumEFormFieldType.TextField,"Which allergies","Pollen","Has allergies","X"),
				Field(EnumEFormFieldType.CheckBox,"Guardian present","X",EFormMinorRules.PatientIsMinor),
				Field(EnumEFormFieldType.TextField,"Guardian's phone","(555)555-0101","Guardian present","X"),
				Field(EnumEFormFieldType.TextField,"Parent or guardian's name","Jordan Sample",EFormMinorRules.PatientIsMinor),
			};
		}

		#region The reserved name is never a label
		[TestMethod]
		public void ReservedName_NeverMatchesAFieldLabelledWithIt() {
			//An imported field labelled with the reserved name is not the parent of the condition's fields, whatever its value.
			EFormField eFormFieldImported=Field(EnumEFormFieldType.CheckBox,EFormMinorRules.PatientIsMinor,"");
			EFormField eFormFieldMinor=Field(EnumEFormFieldType.TextField,"Guardian","Jordan Sample",EFormMinorRules.PatientIsMinor,"X");
			List<EFormField> listEFormFields=new List<EFormField> { eFormFieldImported,eFormFieldMinor };
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			Assert.IsFalse(eFormFieldMinor.IsHiddenCondit,"An unchecked box labelled {PatientIsMinor} must not hide the condition's field.");
			Assert.AreEqual("",EFormFieldChildren.GetParentKey(EFormMinorRules.PatientIsMinor));
			Assert.AreEqual(0,EFormFieldChildren.GetChildren(eFormFieldImported,listEFormFields).Count);
			Assert.AreEqual(0,EFormFieldChildren.CountChildrenToRename(listEFormFields,eFormFieldImported,EFormMinorRules.PatientIsMinor,"Renamed"));
			Assert.AreEqual(0,EFormFieldChildren.RenameParent(listEFormFields,eFormFieldImported,EFormMinorRules.PatientIsMinor,"Renamed"));
			Assert.AreEqual(EFormMinorRules.PatientIsMinor,eFormFieldMinor.ConditionalParent,"A rename never moves the condition's fields.");
			//Nor does a parent's rename to the reserved name take its children there.
			List<EFormField> listEFormFieldsRename=GetForm();
			Assert.AreEqual(0,EFormFieldChildren.RenameParent(listEFormFieldsRename,listEFormFieldsRename[0],"Has allergies",EFormMinorRules.PatientIsMinor));
			Assert.AreEqual("Has allergies",listEFormFieldsRename[1].ConditionalParent);
		}

		[TestMethod]
		public void LabelRefusal_ReservedNameInAnyCase_OtherLabelsAllowed() {
			StringAssert.Contains(EFormMinorRules.GetLabelProblem("{PatientIsMinor}"),"reserved");
			StringAssert.Contains(EFormMinorRules.GetLabelProblem("  {patientisminor} "),"Patient is a minor");
			Assert.AreEqual("",EFormMinorRules.GetLabelProblem("Patient is a minor"),"The display text is an ordinary label.");
			Assert.AreEqual("",EFormMinorRules.GetLabelProblem("Parent or guardian's name"));
			Assert.AreEqual("",EFormMinorRules.GetLabelProblem(""));
			Assert.AreEqual("",EFormMinorRules.GetLabelProblem(null));
		}

		[TestMethod]
		public void ParentText_ShowsAndStoresTheCondition() {
			List<EFormField> listEFormFields=GetForm();
			Assert.AreEqual("Patient is a minor",EFormMinorRules.ToParentText(EFormMinorRules.PatientIsMinor));
			Assert.AreEqual("Has allergies",EFormMinorRules.ToParentText("Has allergies"));
			Assert.AreEqual(EFormMinorRules.PatientIsMinor,EFormMinorRules.FromParentText("Patient is a minor",listEFormFields,false));
			Assert.AreEqual(EFormMinorRules.PatientIsMinor,EFormMinorRules.FromParentText("{patientisminor}",listEFormFields,false));
			Assert.AreEqual("Has allergies",EFormMinorRules.FromParentText("Has allergies",listEFormFields,false));
			Assert.AreEqual("",EFormMinorRules.FromParentText("",listEFormFields,false));
			//A field labelled with the display text keeps Open Dental's meaning when typed, and is the condition when picked as one.
			listEFormFields.Add(Field(EnumEFormFieldType.CheckBox,"Patient is a minor",""));
			Assert.AreEqual("Patient is a minor",EFormMinorRules.FromParentText("Patient is a minor",listEFormFields,false));
			Assert.AreEqual(EFormMinorRules.PatientIsMinor,EFormMinorRules.FromParentText("Patient is a minor",listEFormFields,true));
		}

		[TestMethod]
		public void ParentExists_AcceptsTheReservedName() {
			List<EFormField> listEFormFields=GetForm();
			Assert.IsTrue(EFormMinorRules.DoesParentExist(EFormMinorRules.PatientIsMinor,new List<EFormField>()));
			Assert.IsTrue(EFormMinorRules.DoesParentExist("",listEFormFields));
			Assert.IsTrue(EFormMinorRules.DoesParentExist("Has allergies",listEFormFields));
			Assert.IsFalse(EFormMinorRules.DoesParentExist("Missing field",listEFormFields));
			Assert.IsTrue(EFormMinorRules.HasConditionalParent(listEFormFields[4],listEFormFields),"The designer marks the condition's fields (cnd).");
			Assert.IsTrue(EFormMinorRules.HasConditionalParent(listEFormFields[1],listEFormFields));
			Assert.IsFalse(EFormMinorRules.HasConditionalParent(listEFormFields[0],listEFormFields));
		}
		#endregion The reserved name is never a label

		#region Resolving the condition
		[TestMethod]
		public void Resolve_MinorAdultUnknownBirthdayToday() {
			Assert.AreEqual(EnumEFormPatientMinor.Minor,EFormMinorRules.Resolve(new DateTime(2016,5,1),_dateFilled,18),"10 years old");
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,EFormMinorRules.Resolve(new DateTime(1990,5,1),_dateFilled,18),"36 years old");
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,EFormMinorRules.Resolve(DateTime.MinValue,_dateFilled,18),"No birth date");
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,EFormMinorRules.Resolve(new DateTime(1850,1,1),_dateFilled,18),"Not a usable birth date");
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,EFormMinorRules.Resolve(new DateTime(2008,12,8),_dateFilled,18),"18 today");
			Assert.AreEqual(EnumEFormPatientMinor.Minor,EFormMinorRules.Resolve(new DateTime(2008,12,9),_dateFilled,18),"18 tomorrow");
			Assert.AreEqual(EnumEFormPatientMinor.Minor,EFormMinorRules.Resolve(new DateTime(2008,2,29),new DateTime(2026,2,28),18),"leap day: 17 on 28 Feb");
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,EFormMinorRules.Resolve(new DateTime(2008,2,29),new DateTime(2026,3,1),18),"leap day: 18 on 1 Mar");
			Assert.AreEqual(EnumEFormPatientMinor.NotMinor,EFormMinorRules.Resolve(new DateTime(2010,5,1),_dateFilled,16),"16 with a minor age of 16");
			Assert.AreEqual(EnumEFormPatientMinor.Minor,EFormMinorRules.Resolve(new DateTime(2010,5,1),_dateFilled,21),"16 with a minor age of 21");
		}

		[TestMethod]
		public void NeedsMinorAge_OnlyBetweenItsLimits() {
			Assert.IsFalse(EFormMinorRules.NeedsMinorAge(new DateTime(2026,6,1),_dateFilled),"under 1: a minor whatever the age");
			Assert.IsTrue(EFormMinorRules.NeedsMinorAge(new DateTime(2025,12,8),_dateFilled),"1 today");
			Assert.IsTrue(EFormMinorRules.NeedsMinorAge(new DateTime(2010,1,1),_dateFilled));
			Assert.IsFalse(EFormMinorRules.NeedsMinorAge(new DateTime(2005,12,8),_dateFilled),"21 today: an adult whatever the age");
			Assert.IsFalse(EFormMinorRules.NeedsMinorAge(DateTime.MinValue,_dateFilled),"no birth date");
		}

		[TestMethod]
		public void HiddenFlags_AdultHidesTheConditionAndItsChildren_MinorShows_NotResolvedShows() {
			List<EFormField> listEFormFields=GetForm();
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.NotMinor);
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			CollectionAssert.AreEqual(new[] { false,false,true,true,true },listEFormFields.Select(x => x.IsHiddenCondit).ToArray(),"adult");
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.Minor);
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			CollectionAssert.AreEqual(new[] { false,false,false,false,false },listEFormFields.Select(x => x.IsHiddenCondit).ToArray(),"minor");
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.NotResolved);
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			CollectionAssert.AreEqual(new[] { false,false,false,false,false },listEFormFields.Select(x => x.IsHiddenCondit).ToArray(),"not resolved");
			//For a minor, the condition's check box is an ordinary parent: unchecked, its child hides.
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.Minor);
			listEFormFields[2].ValueString="";
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			Assert.IsFalse(listEFormFields[2].IsHiddenCondit);
			Assert.IsTrue(listEFormFields[3].IsHiddenCondit);
		}

		[TestMethod]
		public void Required_NotForAnAdult_StillForAMinor() {
			List<EFormField> listEFormFields=GetForm();
			listEFormFields[4].IsRequired=true;
			listEFormFields[4].ValueString="";
			EForm eForm=new EForm { ListEFormFields=listEFormFields };
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.NotMinor);
			Assert.AreEqual("",EForms.ValidateRequired(eForm,false).ErrorMsg,"An adult is never asked the guardian's name.");
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.Minor);
			StringAssert.Contains(EForms.ValidateRequired(eForm,false).ErrorMsg,"Parent or guardian's name");
		}

		[TestMethod]
		public void StoredEmpty_ForAnAdult_TheConditionAndItsChildrenOnly() {
			List<EFormField> listEFormFields=GetForm();
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.Minor);
			Assert.AreEqual(0,EFormMinorRules.ClearHiddenByMinorRule(listEFormFields),"Nothing is cleared for a minor.");
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.NotMinor);
			CollectionAssert.AreEqual(new[] { listEFormFields[2],listEFormFields[3],listEFormFields[4] },EFormMinorRules.GetHiddenByMinorRule(listEFormFields));
			Assert.AreEqual(3,EFormMinorRules.ClearHiddenByMinorRule(listEFormFields));
			CollectionAssert.AreEqual(new[] { "X","Pollen","","","" },listEFormFields.Select(x => x.ValueString).ToArray());
		}
		///<summary>The cascade, as the API service leaves fields out (OpenPMS-Dental-API-Service 2d7ad8a): for an adult, a grandchild of a
		///{PatientIsMinor} field (a child of its child, matched on its parent's English label cut to 255 characters) is hidden, never required and
		///stored empty, its row kept; for a minor the chain is ordinary conditional logic.</summary>
		[TestMethod]
		public void Cascade_GrandchildOfAMinorOnlyField_HiddenNotRequiredStoredEmptyForAnAdult() {
			string labelChildLong="The parent or guardian will sign below for the patient "+new string('x',260);
			EFormField eFormFieldMinor=Field(EnumEFormFieldType.CheckBox,"Guardian present","X",EFormMinorRules.PatientIsMinor);
			EFormField eFormFieldChild=Field(EnumEFormFieldType.CheckBox,labelChildLong,"X","Guardian present","X");
			EFormField eFormFieldGrandchild=Field(EnumEFormFieldType.TextField,"Guardian's phone","(555)555-0102",labelChildLong.Substring(0,255),"X");
			eFormFieldGrandchild.IsRequired=true;
			EFormField eFormFieldOther=Field(EnumEFormFieldType.TextField,"Patient name","Alex Sample");
			List<EFormField> listEFormFields=new List<EFormField> { eFormFieldOther,eFormFieldMinor,eFormFieldChild,eFormFieldGrandchild };
			//A minor: the chain is shown, and the grandchild is required.
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.Minor);
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			Assert.IsFalse(eFormFieldGrandchild.IsHiddenCondit,"The grandchild matches its parent's label cut to 255 characters.");
			eFormFieldGrandchild.ValueString="";
			StringAssert.Contains(EForms.ValidateRequired(new EForm { ListEFormFields=listEFormFields },false).ErrorMsg,"Guardian's phone");
			//An adult: all three hidden, nothing required, the answers emptied, the rows kept.
			eFormFieldGrandchild.ValueString="(555)555-0102";
			EFormMinorRules.SetPatientMinor(listEFormFields,EnumEFormPatientMinor.NotMinor);
			EFormFields.SetIsHiddenConditFlags(listEFormFields);
			CollectionAssert.AreEqual(new[] { false,true,true,true },listEFormFields.Select(x => x.IsHiddenCondit).ToArray());
			CollectionAssert.AreEqual(new[] { eFormFieldMinor,eFormFieldChild,eFormFieldGrandchild },EFormMinorRules.GetHiddenByMinorRule(listEFormFields));
			Assert.AreEqual(3,EFormMinorRules.ClearHiddenByMinorRule(listEFormFields));
			Assert.AreEqual(4,listEFormFields.Count,"The rows are kept, stored empty.");
			CollectionAssert.AreEqual(new[] { "Alex Sample","","","" },listEFormFields.Select(x => x.ValueString).ToArray());
			Assert.AreEqual("",EForms.ValidateRequired(new EForm { ListEFormFields=listEFormFields },false).ErrorMsg,"Never required for an adult.");
		}
		#endregion Resolving the condition

		#region Used as
		[TestMethod]
		public void UsedAs_RoundTrip_AnyCase() {
			foreach(EnumEFormSignerUse eFormSignerUse in Enum.GetValues(typeof(EnumEFormSignerUse))) {
				Assert.AreEqual(eFormSignerUse,EFormMinorRules.GetUsedAs(EFormMinorRules.ToReportableName(eFormSignerUse)));
			}
			Assert.AreEqual("SignerName",EFormMinorRules.ToReportableName(EnumEFormSignerUse.SignerName));
			Assert.AreEqual("SignerRelationship",EFormMinorRules.ToReportableName(EnumEFormSignerUse.SignerRelationship));
			Assert.AreEqual("",EFormMinorRules.ToReportableName(EnumEFormSignerUse.None));
			Assert.AreEqual(EnumEFormSignerUse.SignerName,EFormMinorRules.GetUsedAs("signername"));
			Assert.AreEqual(EnumEFormSignerUse.SignerRelationship,EFormMinorRules.GetUsedAs(" SIGNERRELATIONSHIP "));
			Assert.AreEqual(EnumEFormSignerUse.None,EFormMinorRules.GetUsedAs("GuardianName"));
			Assert.AreEqual(EnumEFormSignerUse.None,EFormMinorRules.GetUsedAs(""));
			Assert.AreEqual(EnumEFormSignerUse.None,EFormMinorRules.GetUsedAs(null));
			Assert.AreEqual("Signer's name",EFormMinorRules.GetUsedAsText(EnumEFormSignerUse.SignerName));
		}

		[TestMethod]
		public void UsedAs_SetsTheReportableName_NoneClearsOnlyASignerName() {
			Assert.AreEqual("SignerName",EFormMinorRules.GetReportableNameForUsedAs(EnumEFormSignerUse.SignerName,"GuardianName"));
			Assert.AreEqual("SignerRelationship",EFormMinorRules.GetReportableNameForUsedAs(EnumEFormSignerUse.SignerRelationship,""));
			Assert.AreEqual("",EFormMinorRules.GetReportableNameForUsedAs(EnumEFormSignerUse.None,"signerName"));
			Assert.AreEqual("GuardianName",EFormMinorRules.GetReportableNameForUsedAs(EnumEFormSignerUse.None,"GuardianName"));
		}
		#endregion Used as

		#region The minor age
		private static ApiSettingsSection Section(JsonObject jsonObjectValues,int? defaultAge) {
			ApiSettingsSection apiSettingsSection=new ApiSettingsSection { Part=ApiSettingsParts.Forms,Values=jsonObjectValues };
			SystemSetting systemSetting=new SystemSetting { Part=ApiSettingsParts.Forms,Key=EFormMinorRules.MinorAgeKey,Kind="Setting",Type="Integer",
				Label="Patients younger than this need a guardian's signature",Group="Signing" };
			if(defaultAge!=null) {
				systemSetting.Default=JsonDocument.Parse(defaultAge.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)).RootElement.Clone();
			}
			apiSettingsSection.Entries.Add(systemSetting);
			return apiSettingsSection;
		}

		[TestMethod]
		public void MinorAge_FromTheCatalog_ElseItsDefault_Else18() {
			Assert.AreEqual(16,EFormMinorRules.GetMinorAge(Section(new JsonObject { [EFormMinorRules.MinorAgeKey]=16 },18)));
			Assert.AreEqual(19,EFormMinorRules.GetMinorAge(Section((JsonObject)JsonNode.Parse("{\"Forms.MinorAge\":19}")!,18)),"a value as read");
			Assert.AreEqual(17,EFormMinorRules.GetMinorAge(Section(new JsonObject(),17)),"no value: the entry's default");
			Assert.AreEqual(17,EFormMinorRules.GetMinorAge(Section(new JsonObject { [EFormMinorRules.MinorAgeKey]=30 },17)),"out of 1 to 21: not used");
			Assert.AreEqual(17,EFormMinorRules.GetMinorAge(Section(new JsonObject { [EFormMinorRules.MinorAgeKey]="16" },17)),"not a number: not used");
			Assert.AreEqual(18,EFormMinorRules.GetMinorAge(Section(new JsonObject(),null)),"neither: 18");
			Assert.AreEqual(18,EFormMinorRules.GetMinorAge(null));
			Assert.AreEqual(18,EFormMinorRules.GetMinorAge(ApiSettingsSection.NotServed(ApiSettingsParts.Forms,"The forms part is turned off.")));
		}

		[TestMethod]
		public void ReadMinorAge_NoApi18_NotAnswering18WithAReason_AnswerUsed() {
			Assert.AreEqual(18,EFormMinorRules.ReadMinorAge(null));
			List<string> listLog=new List<string>();
			Assert.AreEqual(18,EFormMinorRules.ReadMinorAge(part => throw new ApiUnavailableException("getCapabilities","The OpenPMS API is not answering."),
				listLog.Add));
			Assert.AreEqual(1,listLog.Count);
			StringAssert.Contains(listLog[0],"not answering");
			string partRead="";
			Assert.AreEqual(15,EFormMinorRules.ReadMinorAge(part => {
				partRead=part;
				return Section(new JsonObject { [EFormMinorRules.MinorAgeKey]=15 },18);
			}));
			Assert.AreEqual("Forms",partRead);
		}
		#endregion The minor age
	}
}
