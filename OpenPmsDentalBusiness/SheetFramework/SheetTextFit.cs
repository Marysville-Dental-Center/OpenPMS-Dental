// Which text of a sheet does not fit into its field on paper or in a PDF, and what staff are told of it. A field that does not grow shows what it has room for; the rest was left out without a word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using PdfSharp.Drawing;

namespace OpenPmsDentalBusiness {
	public static class SheetTextFit {
		private const int COUNT_NAMED=15;
		private const int LENGTH_QUOTED=40;
		///<summary>In points: what is prescribed is never set smaller than this to make it fit, for it is taken as it is read. A layout's own font that is smaller stays.</summary>
		public const float FONT_SIZE_LEAST_PRESCRIBED=8f;
		///<summary>The same for the names and addresses of the patient, the prescriber and the practice.</summary>
		public const float FONT_SIZE_LEAST_NAMES=6f;
		///<summary>How the names of these fields begin.</summary>
		private static readonly string[] _arrayPrefixesNames={ "pat.","patient.","prov.","clinic.","practice." };

		public static bool IsPrescription(SheetTypeEnum sheetType) {
			return sheetType.In(SheetTypeEnum.Rx,SheetTypeEnum.RxMulti,SheetTypeEnum.RxInstruction);
		}

		///<summary>What is prescribed (drug, directions, quantity, and whatever text the sheet has of its own) may not be left out: the prescription is refused. Of a long name or address the user is asked, as on any
		///other sheet: nobody can shorten it, and the patient needs the prescription.</summary>
		public static bool IsRefused(Sheet sheet,SheetField field) {
			return IsPrescription(sheet.SheetType) ? !IsNameOfPrescription(field) : IsCityOfLabel(sheet,field) || IsLastNameToSign(sheet,field);
		}

		private static bool IsLabelToSend(Sheet sheet) {
			return sheet.SheetType.In(SheetTypeEnum.LabelPatient,SheetTypeEnum.LabelCarrier,SheetTypeEnum.LabelReferral);
		}

		///<summary>Without its city line a label is of no use, whatever was agreed to. The labels of a list have the whole address in one text. Any other text of a practice's own label, as a note, is asked about.</summary>
		private static bool IsCityOfLabel(Sheet sheet,SheetField field) {
			if(!IsLabelToSend(sheet)) {
				return false;
			}
			return field.FieldType==SheetFieldType.OutputText ? string.Equals(field.FieldName,"cityStateZip",StringComparison.OrdinalIgnoreCase) : field.FieldType==SheetFieldType.StaticText && HasCity(sheet,field);
		}

		///<summary>A paper that the patient signs, as a consent, the financial agreement or the privacy policies, may not have a part of the last name only.</summary>
		private static bool IsLastNameToSign(Sheet sheet,SheetField field) {
			return field.FieldType.In(SheetFieldType.InputField,SheetFieldType.OutputText) && SheetFieldWords.IsLastName(field.FieldName) && sheet.SheetFields.Exists(x => x.FieldType==SheetFieldType.SigBox);
		}

		private static bool HasCity(Sheet sheet,SheetField field) {
			return SheetLayoutText.IsFromParameter(sheet,field)
				|| SheetLayoutText.GetMarks(sheet,field).Exists(x => x.Name==nameof(EnumStaticTextField.cityStateZip) || x.Name.EndsWith("CityStZip",StringComparison.Ordinal));
		}

		///<summary>On a prescription by how the name of the field begins, elsewhere by the list that the web app has too, or by what the layout has in a fixed text of one line.</summary>
		public static bool IsNameOrAddress(Sheet sheet,SheetField field) {
			if(IsPrescription(sheet.SheetType)) {
				return IsNameOfPrescription(field);
			}
			if(field.FieldType==SheetFieldType.OutputText || field.FieldType==SheetFieldType.InputField) {
				return SheetFieldWords.IsNameOrAddress(field.FieldName);
			}
			if(field.FieldType!=SheetFieldType.StaticText) {
				return false;
			}
			if(IsLabelToSend(sheet)) {
				return SheetLayoutText.IsFromParameter(sheet,field) || SheetLayoutText.HasNameMark(sheet,field);
			}
			//One line, as the layout has it: a paragraph with a name in it is no name. The height and the size can have changed since.
			int height=field.HeightBefore==-1 ? field.Height : field.HeightBefore;
			float fontSize=field.FontSizeBefore==-1 ? field.FontSize : field.FontSizeBefore;
			return height<fontSize*3 && SheetLayoutText.HasNameMark(sheet,field);
		}

		internal static bool IsNameOfPrescription(SheetField field) {
			return field.FieldType==SheetFieldType.OutputText && _arrayPrefixesNames.Any(x => (field.FieldName??"").StartsWith(x,StringComparison.Ordinal));
		}

		///<summary>For a sheet that is laid out: each text that does not fit gets a smaller font, by half a point at a time, when it fits then. Every other field stays as it is.</summary>
		public static void MakeFit(Sheet sheet,bool isPdf) {
			foreach(SheetField field in FindCut(sheet,isPdf).Where(x => x.FieldType!=SheetFieldType.ComboBox)) {
				if(field.GrowthBehavior!=GrowthBehaviorEnum.None && !IsPrescription(sheet.SheetType)) {
					continue;//it has the room that it needs, but is below the end of the page: LayOut
				}
				TryMakeFit(sheet,field,isPdf);
			}
		}

		///<summary>False: it does not fit even in the smallest letters, and has its own size again. A text whose feet have room keeps its size, though the tails of g and y are cut. Once it has to be smaller anyway, half of them are to be
		///seen too, if a size allows that.</summary>
		private static bool TryMakeFit(Sheet sheet,SheetField field,bool isPdf) {
			if(!IsCut(sheet,field,isPdf)) {
				return true;
			}
			float fontSizeLeast=IsNameOrAddress(sheet,field) ? FONT_SIZE_LEAST_NAMES : FONT_SIZE_LEAST_PRESCRIBED;
			float fontSize=field.FontSize;
			foreach(bool isWithTails in new[] { true,false }) {
				for(field.FontSize=fontSize-0.5f;field.FontSize>=fontSizeLeast;field.FontSize-=0.5f) {
					if(!IsCut(sheet,field,isPdf,isWithTails)) {
						return true;
					}
				}
			}
			field.FontSize=fontSize;
			return false;
		}

		///<summary>Lays the sheet out (SheetUtil.CalculateHeights). On a sheet of one page that is no prescription, a long address can push what is below it over the edge, which no single field shows: then all names and addresses get
		///smaller together, and the sheet is laid out anew, until nothing is below the page.</summary>
		public static void LayOut(Sheet sheet,bool isPdf,Action actionCalculateHeights) {
			actionCalculateHeights();
			if(!Sheets.SheetTypeIsSinglePage(sheet.SheetType) || IsPrescription(sheet.SheetType) || !IsBelowPage(sheet,isPdf)) {
				return;
			}
			List<(SheetField field,float fontSize)> listNames=sheet.SheetFields.FindAll(x => IsNameOrAddress(sheet,x)).ConvertAll(x => (x,x.FontSize));
			void LayOutSmaller(float smaller) {
				SheetUtil.ResetHeights(sheet);
				listNames.ForEach(x => x.field.FontSize=Math.Min(x.fontSize,Math.Max(x.fontSize-smaller,FONT_SIZE_LEAST_NAMES)));
				actionCalculateHeights();
			}
			foreach(bool isWithTails in new[] { true,false }) {//as in TryMakeFit
				for(float smaller=0.5f;listNames.Exists(x => x.fontSize-smaller>=FONT_SIZE_LEAST_NAMES);smaller+=0.5f) {
					LayOutSmaller(smaller);
					if(!IsBelowPage(sheet,isPdf,isWithTails)) {
						return;
					}
				}
			}
			LayOutSmaller(0);
		}

		private static bool IsBelowPage(Sheet sheet,bool isPdf,bool isWithTails=false) {
			return sheet.SheetFields.Exists(x => x.YPos+x.Height>sheet.HeightPage && IsCut(sheet,x,isPdf,isWithTails));
		}

		///<summary>True when a name on this sheet, which is laid out, has no room, and it has to be read whose it is before it can be shortened (Sheet.People).</summary>
		public static bool NeedsPeople(Sheet sheet,bool isPdf) {
			return sheet.People==null && SheetPeople.HasAny(sheet) && FindCut(sheet,isPdf).Exists(x => IsNameOrAddress(sheet,x) && SheetPersonNames.NeedsPeople(sheet,x));
		}

		///<summary>What is still missing of a sheet that is laid out, and what becomes of it. The sheet stays as it is.</summary>
		public static List<SheetCutField> FindMissing(Sheet sheet,bool isPdf) {
			return FindCut(sheet,isPdf).ConvertAll(x => {
				string text=x.FieldValue;
				float fontSize=x.FontSize;
				bool isFit=TryShorten(sheet,x,isPdf,out bool isPerson);
				//A label or a lab slip that does not say whose it is, could be taken for another person's. Also when nobody could tell who it is.
				bool isNameMissing=!isFit && (IsLabelToSend(sheet) || sheet.SheetType==SheetTypeEnum.LabSlip) && (isPerson || SheetPersonNames.IsPersonsName(sheet,x));
				SheetCutField sheetCutField=new SheetCutField(sheet,x,isFit ? x.FieldValue : null,isNameMissing || IsRefused(sheet,x));
				x.FieldValue=text;
				x.FontSize=fontSize;
				return sheetCutField;
			});
		}

		///<summary>For a sheet that is laid out and is printed now, after the user was asked: a name that has no room is shortened, down to the first name's initial. What has no room even then loses its end.</summary>
		public static void ShortenNames(Sheet sheet,bool isPdf) {
			foreach(SheetField field in FindCut(sheet,isPdf)) {
				TryShorten(sheet,field,isPdf,out bool _);
			}
		}

		///<summary>True when it fits now. False: the text is the shortest form that there is, in the size of the layout.</summary>
		private static bool TryShorten(Sheet sheet,SheetField field,bool isPdf,out bool isPerson) {
			isPerson=false;
			if(!IsNameOrAddress(sheet,field) || IsCityOfLabel(sheet,field)) {
				return false;
			}
			foreach(string text in SheetPersonNames.GetShorter(sheet,field)) {
				isPerson=true;
				field.FieldValue=text;
				if(TryMakeFit(sheet,field,isPdf)) {
					return true;
				}
			}
			return false;
		}

		///<summary>The fields of a sheet that is laid out already (SheetUtil.CalculateHeights) whose text would not be there in full.</summary>
		public static List<SheetField> FindCut(Sheet sheet,bool isPdf) {
			return sheet.SheetFields.FindAll(x => IsCut(sheet,x,isPdf));
		}

		///<summary>The same for a sheet that is not laid out yet. The sheet itself stays as it is.</summary>
		public static List<SheetField> FindCutBefore(Sheet sheet,bool isPdf,DataSet? dataSet=null,Statement? statement=null,MedLab? medLab=null) {
			return FindCut(LayOutCopy(sheet,isPdf,dataSet,statement,medLab),isPdf);
		}

		///<summary>A copy of the sheet as it comes onto paper or into a PDF.</summary>
		public static Sheet LayOutCopy(Sheet sheet,bool isPdf,DataSet? dataSet=null,Statement? statement=null,MedLab? medLab=null) {
			PdfSharpSetup.Init();
			Sheet sheetCopy=sheet.Copy();
			sheetCopy.DictTreatPlanTables=sheet.DictTreatPlanTables;
			Margins margins=new Margins(0,0,40,60);
			Sheets.SetPageMargin(sheetCopy,margins);
			if(statement!=null) {
				SheetUtil.SetDefaultValueForComboBoxes(sheetCopy);
			}
			LayOut(sheetCopy,isPdf,() => SheetUtil.CalculateHeights(sheetCopy,dataSet,statement,true,margins.Top,margins.Bottom,medLab,isPrintingOnly:!isPdf));
			MakeFit(sheetCopy,isPdf);
			return sheetCopy;
		}

		private static bool IsCut(Sheet sheet,SheetField field,bool isPdf,bool isWithTails=false) {
			bool isComboBox=field.FieldType==SheetFieldType.ComboBox;
			if(!isComboBox && !field.FieldType.In(SheetFieldType.InputField,SheetFieldType.OutputText,SheetFieldType.StaticText)) {
				return false;
			}
			string text=field.FieldValue??"";
			if(isComboBox) {
				text=text.Split(';')[0];
			}
			text=text.TrimEnd();
			if(text=="" || field.Width<=0 || field.Height<=0 || (field.Width<=2 && field.Height<=2)) {//a field of 1x1 is one that nobody is to see
				return false;
			}
			//A sheet with one page never goes on to another: what a field that grew has below the page's end is lost.
			float heightPage=Sheets.SheetTypeIsSinglePage(sheet.SheetType) ? sheet.HeightPage-field.YPos : float.MaxValue;
			if(heightPage<=0) {
				return true;
			}
			//As SheetDrawingJob.DrawFieldComboBox and DrawFieldText draw them.
			string fontName=!isComboBox ? field.FontName : string.IsNullOrEmpty(sheet.FontName) ? FontFamily.GenericMonospace.ToString() : sheet.FontName;
			float fontSize=isComboBox ? field.Height*0.58f : field.FontSize;
			HorizontalAlignment horizontalAlignment=isComboBox ? HorizontalAlignment.Left : field.TextAlign;
			bool isBold=!isComboBox && field.FontIsBold;
			if(isPdf) {
				XFontStyleEx xFontStyle=isBold ? XFontStyleEx.Bold : XFontStyleEx.Regular;
				XFont xfont=isComboBox ? new XFont(fontName,fontSize,xFontStyle) : SheetDrawingJob.CreateXFont(field,xFontStyle);
				return SheetTextDrawing.IsCutX(text,xfont,new RectangleF(field.XPos,field.YPos,field.Width,Math.Min(field.Height,heightPage)),horizontalAlignment,fontName);
			}
			using Font font=new Font(fontName,fontSize,isBold ? FontStyle.Bold : FontStyle.Regular);
			(float baseline,float descent)=SheetTextDrawing.MeasurePrinted(text,font,
				SheetTextDrawing.GetWidthToPrint(text,font,field.Width,field.Height,horizontalAlignment),horizontalAlignment);
			//A field that is a little too low for its font cuts only the tails of g and y: everybody can read that, and many sheets have it. On a prescription, half of the tails have to be there.
			float bottomNeeded=isWithTails || IsPrescription(sheet.SheetType) ? (baseline+descent)/2 : baseline;
			return bottomNeeded>Math.Min(field.Height*1.04f,heightPage)+0.1f;
		}

		///<summary>For a PDF that is made now from a sheet that is laid out. A prescription that lacks a part is refused (ApplicationException); of anything else a line goes into the log, with numbers and the fields' names only.</summary>
		public static void CheckPdf(Sheet sheet) {
			if(!SheetPrescriptionRoom.IsOnOnePaper(sheet)) {
				throw new ApplicationException(SheetPrescriptionRoom.GetTextRefused(sheet.SheetType,isPdf:true));
			}
			MakeFit(sheet,isPdf:true);
			ShortenNames(sheet,isPdf:true);
			List<SheetField> listCut=FindCut(sheet,isPdf:true);
			if(listCut.Count==0) {
				return;
			}
			WriteLog(sheet,listCut,isPdf:true);
			List<SheetField> listRefused=listCut.FindAll(x => IsPrescription(sheet.SheetType) && IsRefused(sheet,x));
			if(listRefused.Count>0) {
				throw new ApplicationException(GetTextRefused(listRefused.ConvertAll(x => new SheetCutField(sheet,x,null,true)),isPdf:true,isQuoted:false));//it may go into a log
			}
		}

		///<summary>For a print or a PDF that nobody is asked about.</summary>
		public static void WriteLog(Sheet sheet,List<SheetField> listCut,bool isPdf) {
			string fields=string.Join(", ",listCut.Select(x => x.FieldType+" "+(x.FieldType==SheetFieldType.StaticText ? "" : x.FieldName)+" at "+x.XPos+","+x.YPos));
			Logger.WriteLine("Text that does not fit, "+(isPdf ? "PDF" : "paper")+": "+sheet.SheetType+", SheetNum "+sheet.SheetNum+", SheetDefNum "+sheet.SheetDefNum+": "+fields,"Sheets");
		}

		public static string GetTextRefused(List<SheetCutField> listCut,bool isPdf,bool isQuoted=true) {
			Sheet sheet=listCut[0].Sheet;
			string why;
			string wayOut;
			if(IsPrescription(sheet.SheetType)) {
				why=isPdf ? "The PDF of the prescription is not made, because a part of the prescription would be missing. This text does not fit into its field:"
					: "The prescription is not printed, because a part of it would be missing. This text does not fit into its field:";
				wayOut="Shorten the text, or have the field made larger in Setup, Forms and Notes, Sheets. Then try again.";
			}
			else if(IsLabelToSend(sheet)) {
				why=isPdf ? "The PDF of the label is not made, because it could not be delivered. This text does not fit on the label:" : "The label is not printed, because it could not be delivered. This text does not fit on the label:";
				wayOut="Shorten the address, or use a larger label. Then try again.";
			}
			else {
				why=isPdf ? "The PDF is not made, because nobody could tell whose it is. This text does not fit into its field:" : "The sheet is not printed, because nobody could tell whose it is. This text does not fit into its field:";
				//A form that was filled out keeps its own fields, whatever is changed in the setup afterwards. The window saves it before it prints.
				wayOut=sheet.SheetNum==0 ? "Have the field made larger in Setup, Forms and Notes, Sheets, and then fill the form out again."
					: isPdf ? "This form is saved in the chart, but its PDF is not made. Have the field made larger in Setup, Forms and Notes, Sheets, and then fill the form out again."
					: "This form is saved in the chart, but not printed. Have the field made larger in Setup, Forms and Notes, Sheets, and then fill the form out again.";
			}
			return Translate(why)+"\r\n"+GetNames(listCut,isQuoted)+"\r\n\r\n"+Translate(wayOut);
		}

		public static string GetTextQuestion(List<SheetCutField> listCut,bool isPdf) {
			List<SheetCutField> listMissing=listCut.FindAll(x => x.Shorter==null);
			List<SheetCutField> listShorter=listCut.FindAll(x => x.Shorter!=null);
			string text="";
			if(listMissing.Count>0) {
				text+=Translate(isPdf ? "A part of this text will be missing in the PDF, because it does not fit into its field:"
					: "A part of this text will be missing on paper, because it does not fit into its field:")+"\r\n"+GetNames(listMissing)+"\r\n\r\n";
			}
			if(listShorter.Count>0) {
				text+=Translate("These names have no room, and will be shorter:")+"\r\n"+GetNames(listShorter)+"\r\n\r\n";
			}
			return text+Translate("It fits when the text is shorter, or when the field is made larger or its font smaller in Setup, Forms and Notes, Sheets.")+"\r\n\r\n"
				+Translate(isPdf ? "Make the PDF anyway?" : "Print anyway?");
		}

		///<summary>Each field once, with how many of the sheets have it when there are several.</summary>
		private static string GetNames(List<SheetCutField> listCut,bool isQuoted=true) {
			bool isOne=listCut.Select(x => x.Sheet).Distinct().Count()==1;
			List<string> listLines=listCut.GroupBy(x => (isOne ? "" : x.Sheet.Description+": ")+GetName(x.Field,isQuoted,x.Sheet)+(isOne && x.Shorter!=null && isQuoted ? ": "+x.Shorter : "")).Select(x => {
				int count=x.Select(y => y.Sheet).Distinct().Count();
				return "- "+x.Key+(isOne ? "" : " ("+count+" "+Translate(count==1 ? "sheet" : "sheets")+")");
			}).ToList();
			if(listLines.Count>COUNT_NAMED) {
				int countMore=listLines.Count-COUNT_NAMED;
				listLines=listLines.Take(COUNT_NAMED).ToList();
				listLines.Add("- "+Translate("and more:")+" "+countMore);
			}
			return string.Join("\r\n",listLines);
		}

		///<summary>As staff call the field: by the list of words, a prescription's also with its drug, others by their name in the setup, and one without a name by how its text begins.</summary>
		public static string GetName(SheetField field,bool isQuoted=true,Sheet? sheet=null) {
			string fieldName=field.FieldName??"";
			if(field.FieldType==SheetFieldType.OutputText || field.FieldType==SheetFieldType.InputField) {
				string number=fieldName.Length>0 && char.IsDigit(fieldName[fieldName.Length-1]) ? fieldName.Substring(fieldName.Length-1) : "";//Sig2, of the second prescription on the page
				string name=(fieldName.StartsWith("rxpat.",StringComparison.Ordinal) ? fieldName.Substring(6) : fieldName).TrimEnd('1','2','3','4','5','6');
				if(name=="Sig" || name=="Disp" || name=="Drug") {
					//Which of several, by its drug. Not in a log, where it stays a number.
					string drug=sheet?.SheetType==SheetTypeEnum.RxMulti && isQuoted ? sheet.SheetFields.Find(x => x.FieldType==SheetFieldType.OutputText && x.FieldName=="Drug"+number)?.FieldValue??"" : "";
					string words=Translate(name=="Sig" ? "the directions" : name=="Disp" ? "the quantity" : "the drug");
					return words+(drug=="" ? (number=="" ? "" : " "+number) : name=="Drug" ? " "+drug : " "+Translate("of")+" "+drug);
				}
				string? wordsFound=SheetFieldWords.Find(sheet?.SheetType??SheetTypeEnum.None,fieldName);
				if(wordsFound!=null) {
					return Translate(wordsFound);
				}
			}
			if(field.FieldType!=SheetFieldType.StaticText) {
				if(!string.IsNullOrWhiteSpace(field.ReportableName)) {
					return field.ReportableName;
				}
				if(!string.IsNullOrWhiteSpace(field.UiLabelMobile)) {
					return field.UiLabelMobile;
				}
				if(fieldName!="" && fieldName!="misc") {
					return fieldName;
				}
			}
			if(!isQuoted) {
				return Translate("a text without a name");
			}
			string text=string.Join(" ",(field.FieldValue??"").Split(';')[0].Split(new[] { '\r','\n','\t',' ' },StringSplitOptions.RemoveEmptyEntries));
			return "\""+(text.Length>LENGTH_QUOTED ? text.Substring(0,LENGTH_QUOTED)+"..." : text)+"\"";
		}

		private static string Translate(string text) {
			return Lans.g("SheetTextFit",text);
		}
	}

	///<summary>A text of a sheet that has no room, and what becomes of it once the user has agreed.</summary>
	public class SheetCutField {
		public readonly Sheet Sheet;
		public readonly SheetField Field;
		///<summary>A person's name in the shorter form that fits. Null: a part of the text is missing.</summary>
		public readonly string? Shorter;
		///<summary>The sheet is not made, whatever the user says.</summary>
		public readonly bool IsRefused;

		public SheetCutField(Sheet sheet,SheetField field,string? shorter,bool isRefused) {
			Sheet=sheet;
			Field=field;
			Shorter=shorter;
			IsRefused=isRefused;
		}
	}
}
