// MA-ROUTE-FORMS and MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, section 5): the rows of sheets, eForms, their layouts, EOBs, screenings, documents and mounts as the
// OpenPMS API has them.
// tools/api-client/rows.txt does not describe them, because each is saved with its parent; reading an answer and comparing a row work as for every other table
// (Rows.ApiRowValues).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>A column no save takes is the API's own (the key, a stamp, who signed and when, a place in a list), or names the parent.
	///A key that is Whole is one the API does not take as null: 0 is none there, as in the program.</summary>
	public static class FormTables {
		private const ApiRowUse BOTH=ApiRowUse.Create|ApiRowUse.Update;

		public static ApiRowTable Sheet { get; }=new ApiRowTable(typeof(Sheet),"sheet","/sheets","SheetNum",new[] {
				new ApiRowColumn("SheetNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("SheetType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<SheetTypeEnum>()),
				new ApiRowColumn("PatNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTimeSheet",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("FontSize",ApiRowKind.Number,BOTH),
				new ApiRowColumn("FontName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Height",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("IsLandscape",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("InternalNote",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ShowInTerminal",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("IsWebForm",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsMultiPage",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsDeleted",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("SheetDefNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DocNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("ClinicNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTSheetEdited",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("HasMobileLayout",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("RevID",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("WebFormSheetID",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTimeSubmitted",ApiRowKind.DateTime,BOTH,isNullable:true),
			});

		public static ApiRowTable SheetField { get; }=new ApiRowTable(typeof(SheetField),"sheetfield","/sheetfields","SheetFieldNum",new[] {
				new ApiRowColumn("SheetFieldNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("SheetNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("FieldType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<SheetFieldType>()),
				new ApiRowColumn("FieldName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FieldValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FontSize",ApiRowKind.Number,BOTH),
				new ApiRowColumn("FontName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FontIsBold",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("XPos",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("YPos",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Height",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("GrowthBehavior",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<GrowthBehaviorEnum>()),
				new ApiRowColumn("RadioButtonValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("RadioButtonGroup",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsRequired",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("TabOrder",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ReportableName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("TextAlign",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<System.Windows.Forms.HorizontalAlignment>()),
				new ApiRowColumn("IsLocked",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("ItemColor",ApiRowKind.Colour,BOTH),
				new ApiRowColumn("DateTimeSig",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("TabOrderMobile",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("UiLabelMobile",ApiRowKind.Text,BOTH),
				new ApiRowColumn("UiLabelMobileRadioButton",ApiRowKind.Text,BOTH),
				new ApiRowColumn("SheetFieldDefNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("CanElectronicallySign",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsSigProvRestricted",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("UserSigned",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			});

		public static ApiRowTable SheetDef { get; }=new ApiRowTable(typeof(SheetDef),"sheetdef","/sheetdefs","SheetDefNum",new[] {
				new ApiRowColumn("SheetDefNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("SheetType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<SheetTypeEnum>()),
				new ApiRowColumn("FontSize",ApiRowKind.Number,BOTH),
				new ApiRowColumn("FontName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Height",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("IsLandscape",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("PageCount",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("IsMultiPage",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("BypassGlobalLock",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<BypassLockStatus>()),
				new ApiRowColumn("HasMobileLayout",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("DateTCreated",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("RevID",ApiRowKind.Whole,ApiRowUse.None),
				new ApiRowColumn("AutoCheckSaveImage",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("AutoCheckSaveImageDocCategory",ApiRowKind.Key,BOTH,isNullable:true),
			});

		public static ApiRowTable SheetFieldDef { get; }=new ApiRowTable(typeof(SheetFieldDef),"sheetfielddef","/sheetfielddefs","SheetFieldDefNum",new[] {
				new ApiRowColumn("SheetFieldDefNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("SheetDefNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("FieldType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<SheetFieldType>()),
				new ApiRowColumn("FieldName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FieldValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FontSize",ApiRowKind.Number,BOTH),
				new ApiRowColumn("FontName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FontIsBold",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("XPos",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("YPos",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Height",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("GrowthBehavior",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<GrowthBehaviorEnum>()),
				new ApiRowColumn("RadioButtonValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("RadioButtonGroup",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsRequired",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("TabOrder",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ReportableName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("TextAlign",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<System.Windows.Forms.HorizontalAlignment>()),
				new ApiRowColumn("IsPaymentOption",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsLocked",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("ItemColor",ApiRowKind.Colour,BOTH),
				new ApiRowColumn("TabOrderMobile",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("UiLabelMobile",ApiRowKind.Text,BOTH),
				new ApiRowColumn("UiLabelMobileRadioButton",ApiRowKind.Text,BOTH),
				new ApiRowColumn("LayoutMode",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<SheetFieldLayoutMode>()),
				new ApiRowColumn("Language",ApiRowKind.Text,BOTH),
				new ApiRowColumn("CanElectronicallySign",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsSigProvRestricted",ApiRowKind.YesNo,BOTH),
			});

		public static ApiRowTable EForm { get; }=new ApiRowTable(typeof(EForm),"eform","/eforms","EFormNum",new[] {
				new ApiRowColumn("EFormNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("FormType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormType>()),
				new ApiRowColumn("PatNum",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("DateTimeShown",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("DateTEdited",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("MaxWidth",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("EFormDefNum",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Status",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormStatus>()),
				new ApiRowColumn("RevID",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ShowLabelsBold",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("SpaceBelowEachField",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("SpaceToRightEachField",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("SaveImageCategory",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateTimeSubmitted",ApiRowKind.DateTime,BOTH,isNullable:true),
			});

		public static ApiRowTable EFormField { get; }=new ApiRowTable(typeof(EFormField),"eformfield","/eformfields","EFormFieldNum",new[] {
				new ApiRowColumn("EFormFieldNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("EFormNum",ApiRowKind.Whole,ApiRowUse.None),
				new ApiRowColumn("PatNum",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("FieldType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormFieldType>()),
				new ApiRowColumn("DbLink",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ValueLabel",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ValueString",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ItemOrder",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("PickListVis",ApiRowKind.Text,BOTH),
				new ApiRowColumn("PickListDb",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsHorizStacking",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsTextWrap",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("FontScale",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("IsRequired",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("ConditionalParent",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ConditionalValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("LabelAlign",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormLabelAlign>()),
				new ApiRowColumn("SpaceBelow",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ReportableName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsLocked",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("Border",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormBorder>()),
				new ApiRowColumn("IsWidthPercentage",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("MinWidth",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("WidthLabel",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("SpaceToRight",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("AutoImport",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("PrefillFromGuar",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("ValueLabelEnglish",ApiRowKind.Text,BOTH),
				new ApiRowColumn("PickListVisEnglish",ApiRowKind.Text,BOTH),
				new ApiRowColumn("DateTimeSig",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
			});

		public static ApiRowTable EFormDef { get; }=new ApiRowTable(typeof(EFormDef),"eformdef","/eformdefs","EFormDefNum",new[] {
				new ApiRowColumn("EFormDefNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("FormType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormType>()),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("DateTCreated",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("IsInternalHidden",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("MaxWidth",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("RevID",ApiRowKind.Whole,ApiRowUse.None),
				new ApiRowColumn("ShowLabelsBold",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("SpaceBelowEachField",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("SpaceToRightEachField",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("SaveImageCategory",ApiRowKind.Key,BOTH,isNullable:true),
			});

		public static ApiRowTable EFormFieldDef { get; }=new ApiRowTable(typeof(EFormFieldDef),"eformfielddef","/eformfielddefs","EFormFieldDefNum",new[] {
				new ApiRowColumn("EFormFieldDefNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("EFormDefNum",ApiRowKind.Whole,ApiRowUse.None),
				new ApiRowColumn("FieldType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormFieldType>()),
				new ApiRowColumn("DbLink",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ValueLabel",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ItemOrder",ApiRowKind.Whole,ApiRowUse.None),
				new ApiRowColumn("PickListVis",ApiRowKind.Text,BOTH),
				new ApiRowColumn("PickListDb",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsHorizStacking",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("IsTextWrap",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("FontScale",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("IsRequired",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("ConditionalParent",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ConditionalValue",ApiRowKind.Text,BOTH),
				new ApiRowColumn("LabelAlign",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormLabelAlign>()),
				new ApiRowColumn("SpaceBelow",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ReportableName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("IsLocked",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("Border",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<EnumEFormBorder>()),
				new ApiRowColumn("IsWidthPercentage",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("MinWidth",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("WidthLabel",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("SpaceToRight",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("AutoImport",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("PrefillFromGuar",ApiRowKind.YesNo,BOTH),
			});

		public static ApiRowTable EobAttach { get; }=new ApiRowTable(typeof(EobAttach),"eobattach","/eobattaches","EobAttachNum",new[] {
				new ApiRowColumn("EobAttachNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("ClaimPaymentNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("DateTCreated",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("FileName",ApiRowKind.Text,ApiRowUse.None),
				new ApiRowColumn("ClaimNumPreAuth",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			});

		public static ApiRowTable Screen { get; }=new ApiRowTable(typeof(Screen),"screen","/screens","ScreenNum",new[] {
				new ApiRowColumn("ScreenNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("Gender",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<PatientGender>()),
				new ApiRowColumn("RaceOld",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<PatientRaceOld>()),
				new ApiRowColumn("GradeLevel",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<PatientGrade>()),
				new ApiRowColumn("Age",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Urgency",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<TreatmentUrgency>()),
				new ApiRowColumn("HasCaries",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<YN>()),
				new ApiRowColumn("NeedsSealants",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<YN>()),
				new ApiRowColumn("CariesExperience",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<YN>()),
				new ApiRowColumn("EarlyChildCaries",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<YN>()),
				new ApiRowColumn("ExistingSealants",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<YN>()),
				new ApiRowColumn("MissingAllTeeth",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<YN>()),
				new ApiRowColumn("Birthdate",ApiRowKind.Date,BOTH,isNullable:true),
				new ApiRowColumn("ScreenGroupNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("ScreenGroupOrder",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Comments",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ScreenPatNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("SheetNum",ApiRowKind.Key,BOTH,isNullable:true),
			});

		public static ApiRowTable ScreenPat { get; }=new ApiRowTable(typeof(ScreenPat),"screenpat","/screenpats","ScreenPatNum",new[] {
				new ApiRowColumn("ScreenPatNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("PatNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("ScreenGroupNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("SheetNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("PatScreenPerm",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<PatScreenPerm>()),
			});

		public static ApiRowTable ScreenGroup { get; }=new ApiRowTable(typeof(ScreenGroup),"screengroup","/screengroups","ScreenGroupNum",new[] {
				new ApiRowColumn("ScreenGroupNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("SGDate",ApiRowKind.Date,BOTH,isNullable:true),
				new ApiRowColumn("ProvName",ApiRowKind.Text,BOTH),
				new ApiRowColumn("ProvNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("PlaceService",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<PlaceOfService>()),
				new ApiRowColumn("County",ApiRowKind.Text,BOTH),
				new ApiRowColumn("GradeSchool",ApiRowKind.Text,BOTH),
				new ApiRowColumn("SheetDefNum",ApiRowKind.Key,BOTH,isNullable:true),
			});

		///<summary>PatNum, FileName and MountItemNum are given once, with the file. The note and the signature are signDocument's, the window saveImageAdjustments'.</summary>
		public static ApiRowTable Document { get; }=new ApiRowTable(typeof(Document),"document","/documents","DocNum",new[] {
				new ApiRowColumn("DocNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("DateCreated",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("DocCategory",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
				new ApiRowColumn("FileName",ApiRowKind.Text,ApiRowUse.Create),
				new ApiRowColumn("ImgType",ApiRowKind.Enum,BOTH,apiRowEnum:EnumOf<ImageType>()),
				new ApiRowColumn("IsFlipped",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("DegreesRotated",ApiRowKind.Number,BOTH),
				new ApiRowColumn("ToothNumbers",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Note",ApiRowKind.Text,ApiRowUse.Create),
				new ApiRowColumn("SigIsTopaz",ApiRowKind.YesNo,ApiRowUse.None),
				new ApiRowColumn("Signature",ApiRowKind.Text,ApiRowUse.None),
				new ApiRowColumn("CropX",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("CropY",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("CropW",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("CropH",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("WindowingMin",ApiRowKind.Whole,ApiRowUse.Create),
				new ApiRowColumn("WindowingMax",ApiRowKind.Whole,ApiRowUse.Create),
				new ApiRowColumn("MountItemNum",ApiRowKind.Key,ApiRowUse.Create,isNullable:true),
				new ApiRowColumn("DateTStamp",ApiRowKind.DateTime,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("ExternalGUID",ApiRowKind.Text,ApiRowUse.None),
				new ApiRowColumn("ProvNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("IsCropOld",ApiRowKind.YesNo,ApiRowUse.None),
				new ApiRowColumn("OcrResponseData",ApiRowKind.Text,ApiRowUse.None),
				new ApiRowColumn("ImageCaptureType",ApiRowKind.Enum,ApiRowUse.None,apiRowEnum:EnumOf<EnumOcrCaptureType>()),
				new ApiRowColumn("PrintHeading",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("ChartLetterStatus",ApiRowKind.Whole,ApiRowUse.None),
				new ApiRowColumn("UserNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
			});

		public static ApiRowTable Mount { get; }=new ApiRowTable(typeof(Mount),"mount","/mounts","MountNum",new[] {
				new ApiRowColumn("MountNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("PatNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("DocCategory",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("DateCreated",ApiRowKind.DateTime,BOTH,isNullable:true),
				new ApiRowColumn("Description",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Note",ApiRowKind.Text,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Height",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ColorBack",ApiRowKind.Colour,BOTH),
				new ApiRowColumn("ProvNum",ApiRowKind.Key,BOTH,isNullable:true),
				new ApiRowColumn("ColorFore",ApiRowKind.Colour,BOTH),
				new ApiRowColumn("ColorTextBack",ApiRowKind.Colour,BOTH),
				new ApiRowColumn("FlipOnAcquire",ApiRowKind.YesNo,BOTH),
				new ApiRowColumn("AdjModeAfterSeries",ApiRowKind.YesNo,BOTH),
			});

		public static ApiRowTable MountItem { get; }=new ApiRowTable(typeof(MountItem),"mountitem","/mountitems","MountItemNum",new[] {
				new ApiRowColumn("MountItemNum",ApiRowKind.Key,ApiRowUse.None),
				new ApiRowColumn("MountNum",ApiRowKind.Key,ApiRowUse.None,isNullable:true),
				new ApiRowColumn("Xpos",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Ypos",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ItemOrder",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Width",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("Height",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("RotateOnAcquire",ApiRowKind.Whole,BOTH),
				new ApiRowColumn("ToothNumbers",ApiRowKind.Text,BOTH),
				new ApiRowColumn("TextShowing",ApiRowKind.Text,BOTH),
				new ApiRowColumn("FontSize",ApiRowKind.Number,BOTH),
			});

		public static ApiRowTable Get<T>() where T:TableBase {
			return All.First(x => x.TypeRow==typeof(T));
		}

		public static IReadOnlyList<ApiRowTable> All { get; }=new[] { Sheet,SheetField,SheetDef,SheetFieldDef,EForm,EFormField,EFormDef,EFormFieldDef,EobAttach,Screen,ScreenPat,ScreenGroup,Document,Mount,
			MountItem };

		///<summary>The specification names the members of these enums as the program does.</summary>
		private static ApiRowEnum EnumOf<T>() where T:struct,Enum {
			return new ApiRowEnum(typeof(T).Name,Enum.GetValues<T>().Select(x => (x.ToString(),Convert.ToInt64(x,CultureInfo.InvariantCulture))).ToArray());
		}
	}
}
