using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Documents;
using Newtonsoft.Json;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EFormFields{

		///<summary></summary>
		public static List<EFormField> GetForForm(long eFormNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EFormField>>(MethodBase.GetCurrentMethod(),eFormNum);
			}
			string command="SELECT * FROM eformfield WHERE EFormNum = "+POut.Long(eFormNum)+" ORDER BY ItemOrder";
			return Crud.EFormFieldCrud.SelectMany(command);
		}

		///<summary></summary>
		public static long Insert(EFormField eFormField){
			ImagesCalls.CheckDirect("EFormFields.Insert");//MA-ROUTE-FORMS: an answer is saved with its form alone, as it is part of what was signed
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				eFormField.EFormFieldNum=Meth.GetLong(MethodBase.GetCurrentMethod(),eFormField);
				return eFormField.EFormFieldNum;
			}
			EnsureEnglishCopies(eFormField);
			return Crud.EFormFieldCrud.Insert(eFormField);
		}

		///<summary>Open Dental 25.2: every eformfield row keeps the English label and pick list next to the possibly translated ones, so conditional
		///logic works in any language. FromDef sets them before translation. This fills them from the current text only when they are still empty,
		///for fields that were made some other way (older code paths, imports of old files).</summary>
		public static void EnsureEnglishCopies(EFormField eFormField){
			Meth.NoCheckMiddleTierRole();
			if(string.IsNullOrEmpty(eFormField.ValueLabelEnglish)){
				eFormField.ValueLabelEnglish=eFormField.ValueLabel??"";
			}
			if(string.IsNullOrEmpty(eFormField.PickListVisEnglish)){
				eFormField.PickListVisEnglish=eFormField.PickListVis??"";
			}
		}

		///<summary>The English label of the field, which is what a child's ConditionalParent names. Falls back to ValueLabel for fields that have no
		///English copy, such as fields built from defs in the designer.</summary>
		public static string GetLabelEnglish(EFormField eFormField){
			Meth.NoCheckMiddleTierRole();
			if(!string.IsNullOrEmpty(eFormField.ValueLabelEnglish)){
				return eFormField.ValueLabelEnglish;
			}
			return eFormField.ValueLabel??"";
		}

		///<summary>The English pick list items, index for index with PickListVis. Falls back to PickListVis when there is no English copy or when the
		///counts differ.</summary>
		public static List<string> GetPickListVisEnglish(EFormField eFormField){
			Meth.NoCheckMiddleTierRole();
			List<string> listVis=(eFormField.PickListVis??"").Split('|').ToList();
			if(string.IsNullOrEmpty(eFormField.PickListVisEnglish)){
				return listVis;
			}
			List<string> listEnglish=eFormField.PickListVisEnglish.Split('|').ToList();
			if(listEnglish.Count!=listVis.Count){
				return listVis;
			}
			return listEnglish;
		}

		///<summary>Sets IsHiddenCondit on every field from the conditional logic: a child shows only when its parent (named by ConditionalParent, the
		///parent's English label) has the value in ConditionalValue. Children of hidden parents are hidden too. Comparisons use the English label and
		///pick list, so a translated form behaves like the English one. Used when filling, validating required fields and auto-importing.
		///API-SET-2: a field with the built-in condition {PatientIsMinor} is hidden, with its children, when its PatientMinor is NotMinor.</summary>
		///<summary>dateShown: the form's day (EForm.DateTimeShown), by which a condition on the age counts: whoever was 17 when the form was filled still has the fields for a minor in it a year later. None: today.</summary>
		public static void SetIsHiddenConditFlags(List<EFormField> listEFormFields,DateTime dateShown=default(DateTime)){
			Meth.NoCheckMiddleTierRole();
			for(int i=0;i<listEFormFields.Count;i++) {
				listEFormFields[i].IsHiddenCondit=false;
			}
			for(int i=0;i<listEFormFields.Count;i++) {
				if(EFormMinorRules.IsHiddenByMinorRule(listEFormFields[i])) {
					listEFormFields[i].IsHiddenCondit=true;
					SetConditFlagChildren(listEFormFields[i],listEFormFields,0,dateShown);//its children hide with it
				}
			}
			for(int i=0;i<listEFormFields.Count;i++) {
				SetConditFlagChildren(listEFormFields[i],listEFormFields,0,dateShown);
			}
		}

		private static void SetConditFlagChildren(EFormField eFormFieldParent,List<EFormField> listEFormFields,int depth,DateTime dateShown){
			if(depth>50){
				return;//protects against a circular chain of parents typed by hand
			}
			string labelParent=GetLabelEnglish(eFormFieldParent);
			if(labelParent==""){
				//this field can't be used as a parent to hide anything right now because it has no value set.
				return;
			}
			if(EFormMinorRules.IsReservedLabel(labelParent)){
				return;//API-SET-2: {PatientIsMinor} is the built-in condition, never a field's label (one imported with it is not a parent)
			}
			if(!eFormFieldParent.FieldType.In(EnumEFormFieldType.CheckBox,EnumEFormFieldType.RadioButtons,EnumEFormFieldType.DateField,EnumEFormFieldType.InsPick)){
				//only these types can be parents. Ins Pick (Open Dental 25.2) shows its insurance fields when the answer is New.
				return;
			}
			string labelParentTrunc=labelParent.Substring(0,Math.Min(labelParent.Length,255));
			for(int i=0;i<listEFormFields.Count;i++) {
				if(listEFormFields[i].ConditionalParent=="" || listEFormFields[i]==eFormFieldParent) {
					continue;
				}
				if(labelParentTrunc!=listEFormFields[i].ConditionalParent){
					continue;
				}
				SetConditFlagChild(eFormFieldParent,listEFormFields[i],listEFormFields,depth,dateShown);
			}
		}

		private static void SetConditFlagChild(EFormField eFormFieldParent,EFormField eFormFieldChild,List<EFormField> listEFormFields,int depth,DateTime dateShown){
			if(eFormFieldParent.IsHiddenCondit){//parent is already hidden
				eFormFieldChild.IsHiddenCondit=true;//also hide all children
				SetConditFlagChildren(eFormFieldChild,listEFormFields,depth+1,dateShown);
				return;
			}
			if(!IsConditionMet(eFormFieldParent,eFormFieldChild,dateShown)){
				eFormFieldChild.IsHiddenCondit=true;
				SetConditFlagChildren(eFormFieldChild,listEFormFields,depth+1,dateShown);
			}
		}

		///<summary>True if the child's ConditionalValue matches the parent's current value. Radio buttons compare the English item, checkboxes the
		///"X" value, and date fields an age rule like "&lt;18" or "&gt;65" (if the rule or date can't be read, the child shows).</summary>
		public static bool IsConditionMet(EFormField eFormFieldParent,EFormField eFormFieldChild,DateTime dateShown=default(DateTime)){
			Meth.NoCheckMiddleTierRole();
			if(eFormFieldParent.FieldType==EnumEFormFieldType.RadioButtons){
				string valParent=GetValParent(eFormFieldParent);
				List<string> listVals=eFormFieldChild.ConditionalValue.Split('|').ToList();
				return listVals.Contains(valParent);
			}
			if(eFormFieldParent.FieldType==EnumEFormFieldType.InsPick){
				List<string> listVals=eFormFieldChild.ConditionalValue.Split('|').ToList();
				return listVals.Contains(EFormInsPick.GetValParentEnglish(eFormFieldParent));
			}
			if(eFormFieldParent.FieldType==EnumEFormFieldType.CheckBox){
				return eFormFieldParent.ValueString==eFormFieldChild.ConditionalValue;
			}
			if(eFormFieldParent.FieldType==EnumEFormFieldType.DateField){
				DateTime dateBirth=DateTime.MinValue;
				try{
					dateBirth=DateTime.Parse(eFormFieldParent.ValueString);
				}
				catch{}
				if(dateBirth==DateTime.MinValue){
					return true;
				}
				int agePatient=dateShown.Year<1880 ? Patients.DateToAge(dateBirth) : Patients.DateToAge(dateBirth,dateShown);
				int ageCondition=-1;
				if(eFormFieldChild.ConditionalValue.StartsWith("<") || eFormFieldChild.ConditionalValue.StartsWith(">")){
					try{
						ageCondition=int.Parse(eFormFieldChild.ConditionalValue.Substring(1));
					}
					catch{ }
				}
				if(ageCondition==-1){
					return true;
				}
				if(eFormFieldChild.ConditionalValue.StartsWith("<")){
					return agePatient<ageCondition;
				}
				return agePatient>ageCondition;
			}
			return false;
		}

		///<summary></summary>
		public static void DeleteForForm(long eFormNum) {
			ImagesCalls.CheckDirect("EFormFields.DeleteForForm");
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),eFormNum);
				return;
			}
			string command="DELETE FROM eformfield WHERE EFormNum = "+POut.Long(eFormNum);
			Db.NonQ(command);
		}

		public static EFormField FromDef(EFormFieldDef eFormFieldDef,long patNum=0){
			EFormField eFormField=new EFormField();
			eFormField.PatNum=patNum;
			eFormField.FieldType=eFormFieldDef.FieldType;
			eFormField.DbLink=eFormFieldDef.DbLink;
			eFormField.ValueLabel=eFormFieldDef.ValueLabel;
			//eFormField.ValueString //set as part of fill
			eFormField.ItemOrder=eFormFieldDef.ItemOrder;
			eFormField.PickListVis=eFormFieldDef.PickListVis;
			eFormField.PickListDb=eFormFieldDef.PickListDb;
			eFormField.IsHorizStacking=eFormFieldDef.IsHorizStacking;
			eFormField.IsTextWrap=eFormFieldDef.IsTextWrap;
			eFormField.Width=eFormFieldDef.Width;
			eFormField.FontScale=eFormFieldDef.FontScale;
			eFormField.IsRequired=eFormFieldDef.IsRequired;
			eFormField.ConditionalParent=eFormFieldDef.ConditionalParent;
			eFormField.ConditionalValue=eFormFieldDef.ConditionalValue;
			eFormField.LabelAlign=eFormFieldDef.LabelAlign;
			eFormField.SpaceBelow=eFormFieldDef.SpaceBelow;
			eFormField.ReportableName=eFormFieldDef.ReportableName;
			eFormField.IsLocked=eFormFieldDef.IsLocked;
			eFormField.Border=eFormFieldDef.Border;
			eFormField.IsWidthPercentage=eFormFieldDef.IsWidthPercentage;
			eFormField.MinWidth=eFormFieldDef.MinWidth;
			eFormField.WidthLabel=eFormFieldDef.WidthLabel;
			eFormField.SpaceToRight=eFormFieldDef.SpaceToRight;
			eFormField.AutoImport=eFormFieldDef.AutoImport;
			eFormField.PrefillFromGuar=eFormFieldDef.PrefillFromGuar;
			//Defs are always English. Keep that text before any translation (Open Dental 25.2), so conditional logic still works when translated.
			eFormField.ValueLabelEnglish=eFormFieldDef.ValueLabel??"";
			eFormField.PickListVisEnglish=eFormFieldDef.PickListVis??"";
			//not a db field, but critical:
			eFormField.EFormFieldDefNum=eFormFieldDef.EFormFieldDefNum;
			return eFormField;
		}

		public static EFormFieldDef ToDef(EFormField eFormField){
			EFormFieldDef eFormFieldDef=new EFormFieldDef();
			eFormFieldDef.FieldType=eFormField.FieldType;
			eFormFieldDef.DbLink=eFormField.DbLink;
			eFormFieldDef.ValueLabel=eFormField.ValueLabel;
			//eFormField.ValueString //set as part of fill
			eFormFieldDef.ItemOrder=eFormField.ItemOrder;
			eFormFieldDef.PickListVis=eFormField.PickListVis;
			eFormFieldDef.PickListDb=eFormField.PickListDb;
			eFormFieldDef.IsHorizStacking=eFormField.IsHorizStacking;
			eFormFieldDef.IsTextWrap=eFormField.IsTextWrap;
			eFormFieldDef.Width=eFormField.Width;
			eFormFieldDef.FontScale=eFormField.FontScale;
			eFormFieldDef.IsRequired=eFormField.IsRequired;
			eFormFieldDef.ConditionalParent=eFormField.ConditionalParent;
			eFormFieldDef.ConditionalValue=eFormField.ConditionalValue;
			eFormFieldDef.LabelAlign=eFormField.LabelAlign;
			eFormFieldDef.SpaceBelow=eFormField.SpaceBelow;
			eFormFieldDef.ReportableName=eFormField.ReportableName;
			eFormFieldDef.IsLocked=eFormField.IsLocked;
			eFormFieldDef.Border=eFormField.Border;
			eFormFieldDef.IsWidthPercentage=eFormField.IsWidthPercentage;
			eFormFieldDef.MinWidth=eFormField.MinWidth;
			eFormFieldDef.WidthLabel=eFormField.WidthLabel;
			eFormFieldDef.SpaceToRight=eFormField.SpaceToRight;
			eFormFieldDef.AutoImport=eFormField.AutoImport;
			eFormFieldDef.PrefillFromGuar=eFormField.PrefillFromGuar;
			eFormFieldDef.EFormFieldDefNum=eFormField.EFormFieldDefNum;//this is the special non-db field
			return eFormFieldDef;
		}

		public static List<EFormField> FromListDefs(List<EFormFieldDef> listEFormFieldDefs,long patNum=0){
			List<EFormField> listEFormFields=new List<EFormField>();
			for(int i=0;i<listEFormFieldDefs.Count;i++) {
				EFormField eFormField=FromDef(listEFormFieldDefs[i],patNum);
				listEFormFields.Add(eFormField);
			}
			return listEFormFields;
		}

		public static FlowDocument DeserializeFlowDocument(string xmlString){
			return DeserializeFlowDocument(xmlString,out _);
		}

		///<summary>One label that isn't rich text must not stop its whole form: then its plain text is shown.</summary>
		///<param name="reasonUnreadable">Blank when the label is rich text or empty. Otherwise what was wrong, without anything of the text.</param>
		public static FlowDocument DeserializeFlowDocument(string xmlString,out string reasonUnreadable){
			reasonUnreadable="";
			if(string.IsNullOrWhiteSpace(xmlString)){
				return new FlowDocument();
			}
			if(TryLoadFlowDocument(xmlString,out FlowDocument flowDocument,out reasonUnreadable)){
				return flowDocument;
			}
			//Forms made by earlier versions have the patient's words in the label as they are, for example an address with "&" in it. The rest of it is rich text.
			string xmlHeld=RemoveNonXmlChars(xmlString);
			string xmlEscaped=Regex.Replace(xmlHeld,@"&(?!(amp|lt|gt|quot|apos|#[0-9]+|#x[0-9a-fA-F]+);)","&amp;");
			if(xmlEscaped!=xmlString && TryLoadFlowDocument(xmlEscaped,out flowDocument,out _)){
				return flowDocument;
			}
			Paragraph paragraph=new Paragraph();
			string[] stringArrayLines=EFormFieldChildren.GetPlainTextFromFlowDocument(xmlHeld).Replace("\r\n","\n").Split('\n');
			for(int i=0;i<stringArrayLines.Length;i++){
				if(i>0){
					paragraph.Inlines.Add(new LineBreak());
				}
				paragraph.Inlines.Add(new Run(stringArrayLines[i]));
			}
			return new FlowDocument(paragraph);
		}

		///<summary>True for a label that is meant as rich text, also when it can't be read. The OpenPMS API asks exactly the same.</summary>
		public static bool IsRichText(string valueLabel){
			return valueLabel!=null && valueLabel.TrimStart().StartsWith("<FlowDocument",StringComparison.Ordinal);
		}

		///<summary>A text on its way into the XML of a rich text label. What XML can't hold, for example a vertical tab in a pasted note, is left out.</summary>
		public static string ToXmlText(string text){
			return RemoveNonXmlChars(text??"").Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;");
		}

		///<summary>By XML 1.0. Half of a surrogate pair is none either.</summary>
		private static string RemoveNonXmlChars(string text){
			StringBuilder stringBuilder=new StringBuilder(text.Length);
			for(int i=0;i<text.Length;i++){
				if(XmlConvert.IsXmlChar(text[i])){
					stringBuilder.Append(text[i]);
				}
				else if(i+1<text.Length && XmlConvert.IsXmlSurrogatePair(text[i+1],text[i])){//the low one comes first
					stringBuilder.Append(text[i]).Append(text[i+1]);
					i++;
				}
			}
			return stringBuilder.ToString();
		}

		private static bool TryLoadFlowDocument(string xmlString,out FlowDocument flowDocument,out string reasonUnreadable){
			flowDocument=null;
			reasonUnreadable="";
			string xamlString=xmlString.Replace("<FlowDocument>","<FlowDocument xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">");
			using StringReader stringReader=new StringReader(xamlString);
			using XmlReader xmlReader=XmlReader.Create(stringReader);
			try{
				flowDocument=XamlReader.Load(xmlReader) as FlowDocument;
				reasonUnreadable=flowDocument==null ? "not a FlowDocument" : "";
			}
			catch(Exception ex) when(ex is XamlParseException || ex is XmlException){
				reasonUnreadable=ex.GetType().Name;//its message can quote the text
			}
			return flowDocument!=null;
		}

		public static string SerializeFlowDocument(FlowDocument flowDocument){
			//a few properties are set because it's coming from a richTextBox.
			//They need to be reset to match out pattern further down when we strip them out.
			Thickness thicknessOriginal=flowDocument.PagePadding;
			flowDocument.PagePadding=new Thickness(0);
			flowDocument.AllowDrop=true;//
			MemoryStream memoryStream=new MemoryStream();
			XmlWriterSettings xmlWriterSettings = new XmlWriterSettings();
			xmlWriterSettings.Encoding = Encoding.UTF8;
			xmlWriterSettings.CloseOutput = false;//for xmlWriter.Close(); to not close the stream
			xmlWriterSettings.OmitXmlDeclaration=true;
			xmlWriterSettings.NewLineHandling=NewLineHandling.None;//new lines inside of runs are translated as a space, messing up the text
			using XmlWriter xmlWriter=XmlWriter.Create(memoryStream,xmlWriterSettings);
			XamlWriter.Save(flowDocument,xmlWriter);
			xmlWriter.Close();
			string xamlString = Encoding.UTF8.GetString(memoryStream.ToArray());
			memoryStream.Dispose();
			//An empty document (a label with no text yet) is written self-closing, <FlowDocument ... />. The pattern below would turn that into an
			//unclosed <FlowDocument>, which DeserializeFlowDocument can't load, so give it a closing tag first.
			xamlString=Regex.Replace(xamlString,@"(<FlowDocument[^>]*?)\s*/>","$1></FlowDocument>");
			string pattern = @"<FlowDocument"
				+"[^>]*"//any number of characters that are not >
				+">";
			xamlString=Regex.Replace(xamlString,pattern,"<FlowDocument>");//get rid of all the attributes like xmlns. We will add that back for viewing.
			byte[] byteArray = Encoding.UTF8.GetBytes(xamlString);
			memoryStream = new MemoryStream(byteArray);
			//memoryStream.Position=0;
			using StreamReader streamReader=new StreamReader(memoryStream);
			string retVal=streamReader.ReadToEnd();
			memoryStream.Dispose();
			flowDocument.PagePadding=thicknessOriginal;
			//This prevents the existing flowDocument in the richTextBox on the screen from shifting slightly.
			//We might also want to take a look at this number when loading up a flowDocument into the UI.
			return retVal;
		}

		///<summary>What the radio button at this place stores. A linked choice without a stored value (As Stored in Db is empty) stores its visible word, as the web forms do: stored as nothing, "Not sure" could not be told from
		///no answer. Blank for a choice that has neither.</summary>
		public static string GetRadioStored(EFormField eFormField,int place) {
			string vis=(eFormField.PickListVis??"").Split('|').ElementAtOrDefault(place)??"";
			if(string.IsNullOrEmpty(eFormField.DbLink)) {
				return vis;
			}
			string db=(eFormField.PickListDb??"").Split('|').ElementAtOrDefault(place)??"";
			return db=="" ? vis : db;
		}

		///<summary>Whether the radio button at this place is the stored answer. Without an answer none is: a form of an earlier version, which stored nothing for a choice without a stored value, doesn't say whether one was
		///made.</summary>
		public static bool IsRadioChosen(EFormField eFormField,int place) {
			string value=eFormField.ValueString??"";
			if(value=="" || GetRadioStored(eFormField,place)!=value) {
				return false;
			}
			return string.IsNullOrEmpty(eFormField.DbLink) || !IsChosenByWordOnly(eFormField,place) || !(eFormField.PickListDb??"").Split('|').Contains(value);//another choice's stored value comes first
		}

		private static bool IsChosenByWordOnly(EFormField eFormField,int place) {
			return ((eFormField.PickListDb??"").Split('|').ElementAtOrDefault(place)??"")=="";
		}

		///<summary>Whether the answer of a linked field is a choice that the practice gave no stored value: the chart has no such value, and the import says so in the patient's word.</summary>
		public static bool IsChoiceWithoutStored(EFormField eFormField) {
			return eFormField.FieldType==EnumEFormFieldType.RadioButtons && !string.IsNullOrEmpty(eFormField.DbLink)
				&& Enumerable.Range(0,(eFormField.PickListVis??"").Split('|').Length).Any(x => IsChosenByWordOnly(eFormField,x) && IsRadioChosen(eFormField,x));
		}

		///<summary>Returns the current value of the parent from the PickListVis. This works in most cases, including when no DbLink. But sometimes a user will have a DbLink and will leave the PickListVis value as an empty string. In those cases, we use the value from the PickListDb instead. If no match can be made, it's usually because user mistyped and we return an empty string.</summary>
		public static string GetValParent(EFormField eFormField) {
			if(eFormField.FieldType!=EnumEFormFieldType.RadioButtons) {//This only works with radiobutton fields.
				return "";
			}
			List<string> listPickListDb=eFormField.PickListDb.Split('|').ToList();
			//Conditional values are stored in English (Open Dental 25.2), so return the English item even on a translated form.
			List<string> listPickListVisTranslated=eFormField.PickListVis.Split('|').ToList();
			List<string> listPickListVis=GetPickListVisEnglish(eFormField);
			int idxDb=listPickListDb.IndexOf(eFormField.ValueString);
			if(idxDb!=-1 && eFormField.DbLink!=""){
				//The value string was found in the PickListDb.
				//We must test to see if the this radiobutton has an empty string in PickListVis
				if(idxDb>=listPickListVis.Count){
					return listPickListDb[idxDb];
				}
				string retVal=listPickListVis[idxDb];
				if(retVal==""){
					return listPickListDb[idxDb];
				}
				return retVal;
			}
			//value not found in PickListDb
			if(eFormField.DbLink!=""){
				int idxWord=Enumerable.Range(0,listPickListVisTranslated.Count).FirstOrDefault(x=>IsRadioChosen(eFormField,x),-1);
				if(idxWord!=-1 && idxWord<listPickListVis.Count) {
					return listPickListVis[idxWord];//a choice without a stored value
				}
				//They typed it wrong
				return "";
			}
			//This radioButton group does not have a DbLink
			//Our UI requires values on labels when no DbLink, although I suppose that could change some day.
			//Anyway, we don't have to worry about empty strings here.
			//The value string holds the item as shown, which is translated on a translated form.
			int idxVis=listPickListVisTranslated.IndexOf(eFormField.ValueString);
			if(idxVis==-1){
				idxVis=listPickListVis.IndexOf(eFormField.ValueString);
			}
			if(idxVis!=-1 && idxVis<listPickListVis.Count){
				return listPickListVis[idxVis];
			}
			//value not found in PickListVis
			return "";
		}

		///<summary>If isLastInHorizStack then this field can have "space below" set. It could be last in h-stack, or it could be all by itself.</summary>
		public static bool IsLastInHorizStack(EFormField eFormField,List<EFormField> listEFormFields){
			Meth.NoCheckMiddleTierRole();
			int idx=listEFormFields.IndexOf(eFormField);
			if(idx==listEFormFields.Count-1){//it's the last field
				return true;
			}
			else if(listEFormFields[idx+1].FieldType==EnumEFormFieldType.PageBreak){
				return true;
			}
			else if(!listEFormFields[idx+1].IsHorizStacking){//the next field is not horiz stacking
				return true;
			}
			return false;
		}

		///<summary></summary>
		public static bool IsPreviousStackable(EFormField eFormField,List<EFormField> listEFormFields){
			Meth.NoCheckMiddleTierRole();
			int idx=listEFormFields.IndexOf(eFormField);
			if(idx>0 && EFormFieldDefs.IsHorizStackableType(listEFormFields[idx-1].FieldType)){
				return true;
			}
			return false;
		}

		///<summary>Guaranteed to never be -1. Could be list.Count, indicating that it's supposed to go after the last item in the list.</summary>
		public static int GetLastIdxThisPage(List<EFormField> listEFormFields,int page){
			Meth.NoCheckMiddleTierRole();
			int pageCur=1;
			for(int i=0;i<listEFormFields.Count;i++){
				if(i==listEFormFields.Count-1){
					return listEFormFields.Count;//whether or not we have a page number match
				}
				if(listEFormFields[i].FieldType!=EnumEFormFieldType.PageBreak){
					continue;
				}
				//so we have a page break
				if(pageCur==page){
					return i;//the idx of the page break itself
				}
				pageCur++;
			}
			return listEFormFields.Count;//even though it's impossible to get to this point.
		}

		///<summary>Returns all sibings in a horizontal stack. Only includes the field passed in if includeSelf is true. If not in a h-stack, then it returns empty list. Even if the current field is not stacking, it can be part of a stack group if the next field is set as stacking. Because this is used from the editor and the user can check or uncheck the stacking box, we must ignore eFormField.IsHorizStacking and instead pass in the current stacking state from the checkbox as isThisFieldHStacking.</summary>
		public static List<EFormField> GetSiblingsInStack(EFormField eFormField,List<EFormField> listEFormFields,bool isThisFieldHStacking,bool includeSelf=false){
			Meth.NoCheckMiddleTierRole();
			List<EFormField> listEFormFieldsRet=new List<EFormField>();
			if(includeSelf){
				listEFormFieldsRet.Add(eFormField);
			}
			//work backward
			int idx=listEFormFields.IndexOf(eFormField);
			bool isPreviousSibling=false;
			if(idx>0 && EFormFieldDefs.IsHorizStackableType(listEFormFields[idx-1].FieldType)//previous must be stackable (probably already enforced)
				&& isThisFieldHStacking)//and we are stacking
			{
				isPreviousSibling=true;
			}
			if(isPreviousSibling){
				listEFormFieldsRet.Insert(0,listEFormFields[idx-1]);
				//now we can work backward and check to see if previous ones are actually stacked
				for(int i=idx-1;i>=0;i--){
					if(!listEFormFields[i].IsHorizStacking){
						break;//we've reached the end of stacking
					}
					//this one was already added.
					//If it's stacked, then that means we add the previous field (idx-2) and keep going
					listEFormFieldsRet.Insert(0,listEFormFields[i-1]);
					//this won't crash at zero because the 0 field won't be stacked.
				}
			}
			//now work forward
			for(int i=idx+1;i<listEFormFields.Count;i++){
				if(!listEFormFields[i].IsHorizStacking){
					break;
				}
				//this one is stacked, so add it to our list and keep going
				listEFormFieldsRet.Add(listEFormFields[i]);
			}
			return listEFormFieldsRet;
		}

		private class W{
			///<summary>This contains normalized percentages. Example 40.</summary>
			public double Percentage;
			public EFormField EFormField_;
			///<summary>named to make it clear that we will still need to remove margins, etc.</summary>
			public double MinWidthPlusMargin;
			///<summary>named to make it clear that we will still need to remove margins, etc.</summary>
			public double WidthPlusMargin;
			///<summary>The excess above each min width or above 0 if there is no minWidth</summary>
			public double AboveMin;
			///<summary>0-based. When the controls need to wrap, this keeps track of which row it's in. 0 if no wrapping.</summary>
			public int RowNum;
			///<summary>This percentage is renormalized within the wrapped row that the field ends up in.</summary>
			public double PercentThisRow;

			public override string ToString() {
				return EFormField_.ValueLabel;
			}
		}

		///<summary>spaceToRightEachField refers to the EForm or EFormDef default.</summary>
		public static double CalcFieldWidth(EFormField eFormField,List<EFormField> listEFormFields,double widthAvail,double spaceToRightEachField){
			double marginLeftOfPage=5;
			//double marginRightOfField=10;
			int paddingLeft=4;//The amount of padding on the left side of each field within its border box.
			int paddingRight=4;//The amount of padding on the right side of each field within its border box.
			int thicknessLRBorders=2;//This is the sum of the thickness of the left and right of the border box. It's 1+1=2
			List<EFormField> listEFormFieldsInStack=EFormFields.GetSiblingsInStack(eFormField,listEFormFields,eFormField.IsHorizStacking,includeSelf:true);
			if(!eFormField.IsWidthPercentage){//fixed width
				double spaceRightOfField=PrefC.GetInt(PrefName.EformsSpaceToRightEachField);
				if(spaceToRightEachField!=-1){
					spaceRightOfField=spaceToRightEachField;
				}
				if(eFormField.SpaceToRight!=-1){
					spaceRightOfField=eFormField.SpaceToRight;
				}
				widthAvail-=marginLeftOfPage+spaceRightOfField;
				if(eFormField.Border==EnumEFormBorder.None) {
					widthAvail-=paddingLeft;
					widthAvail-=1;//left border box thickness
				}
				else {//3D
					widthAvail-=paddingLeft+paddingRight;
					widthAvail-=thicknessLRBorders;
				}
				if(widthAvail<0) {
					widthAvail=0;
				}
				if(eFormField.Width==0){//no width specified
					if(listEFormFieldsInStack.Count>1){//stacking
						return 100;//This gracefully handles missing widths.
					}
					else{//all alone
						return widthAvail;//so full width
					}
				}
				if(eFormField.Width<widthAvail){//will fit
					return eFormField.Width;
				}
				return widthAvail;//full width
			}
			//Width is percentage from here down----------------------------------------------------------------------------------------
			//Only allowed for the stackable fields: text, label, date, and checkbox.
			//We must always calculate the width of all fields within the same stack group
			//Order does matter now.
			List<W> listWs=new List<W>();
			W wOurs=null;
			for(int i=0;i<listEFormFieldsInStack.Count;i++){
				W w=new W();
				w.EFormField_=listEFormFieldsInStack[i];
				if(listEFormFieldsInStack[i].Width==0){//not specified, so we must gracefully handle
					if(listEFormFieldsInStack.Count>1){//stacking
						w.Percentage=100;//an arbitrary default to gracefully handle
					}
					else{//all alone
						w.Percentage=100;//fill entire width
					}
				}
				else{
					w.Percentage=listEFormFieldsInStack[i].Width;
				}
				if(eFormField==listEFormFieldsInStack[i]){
					wOurs=w;
				}
				listWs.Add(w);
			}
			double totalPercent=listWs.Sum(x=>x.Percentage);
			//totalPercent is allowed to be less than 100, but not greater:
			if(totalPercent>100){
				//Normalize to 100%
				double ratioNormalize=100d/(double)totalPercent;//this ratio will be <1
				for(int i=0;i<listWs.Count;i++){
					listWs[i].Percentage=listWs[i].Percentage*ratioNormalize;
				}
			}
			//So now they add up to 100 or less
			//We have to do percentage math in such a way that vertical columns can be created, even with varying numbers of fields.
			//Example: 40-40-20 should line up with 40-40
			//This means available width should not include the left, but should include the right margin.
			//And then the calculated width will be for the field plus all padding and border, and also right margin.
			widthAvail-=marginLeftOfPage;
			if(widthAvail<0){//make sure it isn't negative.
				widthAvail=0;
			}
			//set MinWidthPlusMargin for each field
			for(int i=0;i<listWs.Count;i++){
				double spaceRightOfField=PrefC.GetInt(PrefName.EformsSpaceToRightEachField);
				if(spaceToRightEachField!=-1){
					spaceRightOfField=spaceToRightEachField;
				}
				if(listWs[i].EFormField_.SpaceToRight!=-1){
					spaceRightOfField=listWs[i].EFormField_.SpaceToRight;
				}
				listWs[i].MinWidthPlusMargin=listWs[i].EFormField_.MinWidth+spaceRightOfField;
				if(listEFormFieldsInStack[i].Border==EnumEFormBorder.None) {
					listWs[i].MinWidthPlusMargin+=paddingLeft;
					listWs[i].MinWidthPlusMargin+=1;//left border box thickness
				}
				else {//3D
					listWs[i].MinWidthPlusMargin+=paddingLeft+paddingRight;
					listWs[i].MinWidthPlusMargin+=thicknessLRBorders;
				}
			}
			for(int i=0;i<listWs.Count;i++){
				//shrink each field to percentage
				listWs[i].WidthPlusMargin=listWs[i].Percentage*widthAvail/100d;
				if(listWs[i].EFormField_.MinWidth==0){
					listWs[i].AboveMin=listWs[i].WidthPlusMargin;
				}
				else if(listWs[i].WidthPlusMargin<listWs[i].MinWidthPlusMargin){//would be under min
					//example field WidthPlusMargin=20, but MinWidthPlusMargin=40, so bump width back up to 40. That's 0 aboveMin.
					listWs[i].WidthPlusMargin=listWs[i].MinWidthPlusMargin;
					listWs[i].AboveMin=0;
				}
				else{
					//example field widthPlusMargin=50 and minWidthPlusMargin=40, so widthPlusMargin stays at 50. That's 10 aboveMin (width-minWidth)
					listWs[i].AboveMin=listWs[i].WidthPlusMargin-listWs[i].MinWidthPlusMargin;
				}
			}
			//Because we limited to minWidths, we can be over our avail width
			double totalAboveMin=listWs.Sum(x=>x.AboveMin);
			double totalAboveAvail=listWs.Sum(x=>x.WidthPlusMargin)-widthAvail;
			//totalAboveAvail could be a very tiny number, so we treat anything under .1 as zero
			if(totalAboveMin==0 //they've all hit their min
				|| totalAboveAvail<=0.1)//or: fields are already calculated and fit inside available space.
			{
				//This fixes 'Bug: Set a text field to 60%. Add min width of 100. It shouldn't change, but it does shift to fill 100%.'
			}
			else{
				for(int i=0;i<listWs.Count;i++){
					if(listWs[i].AboveMin==0){
						continue;
					}
					//shrink it proportionally
					listWs[i].WidthPlusMargin-=totalAboveAvail*listWs[i].AboveMin/totalAboveMin;
					//but that might overshoot min again, so
					if(listWs[i].WidthPlusMargin<listWs[i].MinWidthPlusMargin){
						listWs[i].WidthPlusMargin=listWs[i].MinWidthPlusMargin;
					}
				}
			}
			//All fields are now as small as they are going to get except for when one field remains in a row.
			//Because of min widths on each field, we might now have some wrapping going on.
			//We want add some extra behavior when percentage fields wrap.
			//We want to recalculate them again to fill available space on their new row.
			//This makes them look nice by lining up nicely along the right.
			//The original percentages make them look good on a big screen, 
			//and this recalculation below will make them look good on medium and smaller screens, all the way down to phones with a single column of fields.
			//Examples:
			//40-20-20 This is not initially full, so once it hits min width, fields will start wrapping without any expansion.
			//Also, because of this scenario, we don't expand if only one row.
			//The scenarios below will be more typical:
			//50-25-25 should convert to 67-33,33 and 100,50-50 and 100,100,100
			//25-25-25-25 should convert to 33-33-33,33 and 50-50,50-50 and 100,100,100,100
			//40-20-20-20 should convert to 50-25-25,25 and 67-33,33-33 and 100,50-50,50
			//20-20-20-20-20 should convert to 25-25-25-25,25 and 33-33-33,33-33 and 50-50,50-50,50 and 100,100,100,100,100
			//Now this will only work properly if the minWidths are also proportional.
			//Because the math must actually start with the minWidths, and then it must scale them up proportional to their original percentages.
			//First, split them up into rows
			double widthThisRow=0;
			int rowNum=0;
			for(int i=0;i<listWs.Count;i++){
				bool areOthersInRow=listWs.Any(x=>x.RowNum==rowNum);//false positive on i=1
				if(i==0 || !areOthersInRow){
					//This is needed for when available space gets very narrow.
					//Of course we want at least one field on each row.
					widthThisRow+=listWs[i].WidthPlusMargin;
					listWs[i].RowNum=rowNum;
					continue;
				}
				widthThisRow+=listWs[i].WidthPlusMargin;
				if(widthThisRow<=widthAvail+0.1){//for rounding error
					listWs[i].RowNum=rowNum;
					continue;
				}
				//this field won't fit
				rowNum++;
				listWs[i].RowNum=rowNum;//it goes on next row
				widthThisRow=listWs[i].WidthPlusMargin;
			}
			//We want to measure the width remaining on each row in order to know how much to increase.
			//We convert that width into a percentage that the fields would need to increase
			//If it's not the last row, we increase to fill.
			//If it is the last row and at least one other row has more than one field, then we increase the last row by the greatest growth of previous rows.
			int rowCount=listWs.Max(x=>x.RowNum)+1;//plus one because it's a count
			double percentGrowthMost=0;
			for(int r=0;r<rowCount;r++){
				List<W> listWsThisRow=listWs.FindAll(x=>x.RowNum==r);
				if(totalPercent<100){//original percent did not fill entire row
					if(listWsThisRow.Count==1){//if only one field left
						if(listWsThisRow[0].WidthPlusMargin>widthAvail){//and it's too big to fit
							listWsThisRow[0].WidthPlusMargin=widthAvail;//shrink to keep from spilling over
						}
					}
					continue;//don't do any of the growth below
				}
				if(rowCount==1){
					break;//if there's just one row, we don't do any of this
				}
				double widthRemainThisRow=widthAvail-listWsThisRow.Sum(x=>x.WidthPlusMargin);
				if(widthRemainThisRow<0){
					//must be a single field on this row that is bigger than the avail space because of min width
					if(listWsThisRow.Count>1){
						throw new Exception();//just proving it to myself
					}
					//make it full width
					listWsThisRow[0].WidthPlusMargin=widthAvail;
					continue;
				}
				//what percentage would we use to expand to fill that remining width?
				//Example widthRemain=56, 2 fields are 40+80=120. 56/120=47% growth. 40x.47=19, 80x.47=38. 19+38=57
				double percentGrowthThisRow=widthRemainThisRow/listWsThisRow.Sum(x=>x.WidthPlusMargin);
				if(r==rowCount-1){
					//last row
					if(percentGrowthMost>0){
						for(int i=0;i<listWsThisRow.Count;i++){ 
							listWsThisRow[i].WidthPlusMargin+=listWsThisRow[i].WidthPlusMargin*percentGrowthMost;
							//example 80x.47=38
						}
					}
					else{
						//no previous row has multiple fields, so fill this row completely.
						//This works even if this row has two fields.
						for(int i=0;i<listWsThisRow.Count;i++){ 
							listWsThisRow[i].WidthPlusMargin+=listWsThisRow[i].WidthPlusMargin*percentGrowthThisRow;
							//example 80x.47=38
						}
					}
					break;
				}
				//not last row
				for(int i=0;i<listWsThisRow.Count;i++){ 
					listWsThisRow[i].WidthPlusMargin+=listWsThisRow[i].WidthPlusMargin*percentGrowthThisRow;
					//example 80x.47=38
				}
				if(percentGrowthThisRow>percentGrowthMost && listWsThisRow.Count>1){
					percentGrowthMost=percentGrowthThisRow;
				}
				//Since we're growing from the the starting point of minWidth, we don't need to check minWidth again.
			}
			//Remove one pixel from the last field in each row to keep it from prematurely wrapping
			for(int r=0;r<rowCount;r++){
				W w=listWs.FindAll(x=>x.RowNum==r).Last();
				w.WidthPlusMargin--;
			}
			double retVal=wOurs.WidthPlusMargin;
			//this is the only one we care about even though we just calculated the entire h-stack.
			//Now, we need to strip off the white space to get our actual field width.
			double spaceRightOfField2=PrefC.GetInt(PrefName.EformsSpaceToRightEachField);
			if(spaceToRightEachField!=-1){
				spaceRightOfField2=spaceToRightEachField;
			}
			if(wOurs.EFormField_.SpaceToRight!=-1){
				spaceRightOfField2=wOurs.EFormField_.SpaceToRight;
			}
			retVal-=spaceRightOfField2;
			if(eFormField.Border==EnumEFormBorder.None) {
				retVal-=paddingLeft;
				retVal-=1;//left border box thickness
			}
			else {//3D
				retVal-=paddingLeft+paddingRight;
				retVal-=thicknessLRBorders;
			}
			if(retVal<0){
				retVal=0;
			}
			return retVal;
		}

		public static bool IsAnyChanged(List<EFormField> listEFormFieldsNew,List<EFormField> listEFormFieldsOld){
			//This doesn't need to test whether any have been added or removed because fields on existing eForms can't be added or removed.
			//This also doesn't need to worry about order because fields onexisting eForms can't be reordered.
			if(listEFormFieldsNew.Count!=listEFormFieldsOld.Count){
				//this should never happen
				return true;
			}
			bool isChanged=false;
			for(int i=0;i<listEFormFieldsNew.Count;i++){
				isChanged|=Crud.EFormFieldCrud.UpdateComparison(listEFormFieldsNew[i],listEFormFieldsOld[i]);
			}
			return isChanged;
		}

		///<summary>Open Dental 26.1 (eformfield.DateTimeSig): call on save, before the fields are compared and stored. listEFormFieldsOld is the copy
		///taken when the form opened or was last saved, in the same order (fields of a filled form can't be added, removed or reordered). For each
		///signature box: a signature that is new or different from the old one gets the time from funcNow (the server time); a cleared signature
		///gets MinValue; an unchanged signature keeps its time, so saving again without touching it changes nothing. Other field types are left
		///alone. Returns true if any time changed.</summary>
		public static bool SetDateTimeSigs(List<EFormField> listEFormFields,List<EFormField> listEFormFieldsOld,Func<DateTime> funcNow){
			bool isChanged=false;
			DateTime? dateTimeNow=null;
			for(int i=0;i<listEFormFields.Count;i++){
				EFormField eFormField=listEFormFields[i];
				if(eFormField.FieldType!=EnumEFormFieldType.SigBox){
					continue;
				}
				if(!IsSigned(eFormField)){
					if(eFormField.DateTimeSig!=DateTime.MinValue){
						eFormField.DateTimeSig=DateTime.MinValue;
						isChanged=true;
					}
					continue;
				}
				EFormField eFormFieldOld=null;
				if(listEFormFieldsOld!=null && i<listEFormFieldsOld.Count && listEFormFieldsOld[i].FieldType==EnumEFormFieldType.SigBox){
					eFormFieldOld=listEFormFieldsOld[i];
				}
				if(eFormFieldOld!=null && IsSigned(eFormFieldOld) && eFormFieldOld.ValueString==eFormField.ValueString){
					continue;//unchanged signature keeps its time
				}
				if(dateTimeNow==null){
					dateTimeNow=funcNow();
				}
				eFormField.DateTimeSig=dateTimeNow.Value;
				isChanged=true;
			}
			return isChanged;
		}

		///<summary>True for a signature box that holds a signature. ValueString starts with 0 or 1 (Topaz), followed by the signature.</summary>
		public static bool IsSigned(EFormField eFormField){
			return eFormField.FieldType==EnumEFormFieldType.SigBox && eFormField.ValueString!=null && eFormField.ValueString.Length>1;
		}

		///<summary>The caption shown under a signed signature box, on screen and in prints (Open Dental 26.1). Empty when the box is not signed or the
		///time was not recorded (signed before 26.1).</summary>
		public static string GetSigCaption(EFormField eFormField){
			if(!IsSigned(eFormField) || eFormField.DateTimeSig.Year<1880){
				return "";
			}
			return Lans.g("EForms","Signed")+" "+eFormField.DateTimeSig.ToShortDateString()+" "+eFormField.DateTimeSig.ToShortTimeString();
		}

		///<summary></summary>
		public static List<EFormField> GetDeepCopy(List<EFormField> listEFormFields){
			List<EFormField> listEFormFieldsRet=new List<EFormField>();
			for(int i=0;i<listEFormFields.Count;i++){
				listEFormFieldsRet.Add(listEFormFields[i].Copy());
			}
			return listEFormFieldsRet;
		}
		
		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<EFormField> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EFormField>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM eformfield WHERE PatNum = "+POut.Long(patNum);
			return Crud.EFormFieldCrud.SelectMany(command);
		}
		
		///<summary>Gets one EFormField from the db.</summary>
		public static EFormField GetOne(long eFormFieldNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EFormField>(MethodBase.GetCurrentMethod(),eFormFieldNum);
			}
			return Crud.EFormFieldCrud.SelectOne(eFormFieldNum);
		}

		

		///<summary></summary>
		public static void Update(EFormField eFormField){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),eFormField);
				return;
			}
			Crud.EFormFieldCrud.Update(eFormField);
		}

		///<summary></summary>
		public static void Delete(long eFormFieldNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),eFormFieldNum);
				return;
			}
			Crud.EFormFieldCrud.Delete(eFormFieldNum);
		}

		*/



	}
}