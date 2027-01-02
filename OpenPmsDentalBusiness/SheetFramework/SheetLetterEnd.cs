// The end of a letter: the closing, the name below it and the last line of the text stay on one page, above the bottom margin, at the distances of the layout (docs/specs/sheet-fit.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>For a letter whose fields have grown (SheetUtil.CalculateHeights), instead of the ordinary page break of its text.</summary>
	internal class SheetLetterEnd {
		///<summary>A text is 4% higher on paper than it is measured (GraphicsHelper.DrawString).</summary>
		private const double FACTOR_PAPER=1.04;
		///<summary>A field that begins further below the one before it belongs to the foot of the letter, not to its closing.</summary>
		private const int DISTANCE_CLOSING=150;
		private readonly Sheet _sheet;
		private readonly SheetField _fieldText;
		private readonly double _factor;
		///<summary>All that is below the text, with the distance from the text's end.</summary>
		private readonly List<(SheetField field,int distance)> _listBelow;
		///<summary>From the text's end to the end of the closing.</summary>
		private readonly int _heightClosing;

		private SheetLetterEnd(Sheet sheet,SheetField fieldText,double factor,List<(SheetField field,int distance)> listBelow,int heightClosing) {
			_sheet=sheet;
			_fieldText=fieldText;
			_factor=factor;
			_listBelow=listBelow;
			_heightClosing=heightClosing;
		}

		///<summary>Null for any other sheet, and for a letter whose closing has room above the bottom margin of the first page, or is where the layout has it. Paper and PDF decide alike, by the height on paper.</summary>
		public static SheetLetterEnd? Find(Sheet sheet,bool isPaper) {
			if(!sheet.SheetType.In(SheetTypeEnum.PatientLetter,SheetTypeEnum.ReferralLetter) || sheet.IsBottomMarginKept) {
				return null;
			}
			SheetField? fieldText=sheet.SheetFields.Where(x => x.FieldType.In(SheetFieldType.StaticText,SheetFieldType.OutputText,SheetFieldType.InputField) && x.GrowthBehavior==GrowthBehaviorEnum.DownGlobal
				&& !string.IsNullOrWhiteSpace(x.FieldValue)).OrderBy(x => x.YPos).LastOrDefault();
			if(fieldText==null) {
				return null;
			}
			double factor=isPaper ? FACTOR_PAPER : 1;
			int bottomText=GetBottom(fieldText,factor);
			List<(SheetField field,int distance)> listBelow=sheet.SheetFields.Where(x => !x.FieldType.In(SheetFieldType.Parameter,SheetFieldType.MobileHeader) && x.YPos>=fieldText.YPos+fieldText.Height)
				.OrderBy(x => x.YPos).Select(x => (x,x.YPos-bottomText)).ToList();
			int heightClosing=0;
			bool isPushedDown=false;
			foreach((SheetField field,int distance) in listBelow) {
				int heightShown=SheetUtil.GetBottomShown(field)-field.YPos;
				if(heightShown<0) {
					continue;//an empty text
				}
				if(distance-heightClosing>DISTANCE_CLOSING) {
					break;
				}
				heightClosing=Math.Max(heightClosing,distance+heightShown);
				isPushedDown|=field.IsPushedDown;
			}
			if(heightClosing==0 || !isPushedDown || GetBottom(fieldText,FACTOR_PAPER)+heightClosing<=GetPageEnd(sheet,0)) {
				return null;
			}
			return new SheetLetterEnd(sheet,fieldText,factor,listBelow,heightClosing);
		}

		///<summary>Breaks the text between its lines and places what is below it. Returns the pieces of the text. breakText: the ordinary page break, which adds the pieces to the sheet.</summary>
		public List<SheetField> Place(Action<SheetField,Sheet> breakText) {
			_sheet.IsBottomMarginKept=true;
			HashSet<SheetField> hashSetBefore=new HashSet<SheetField>(_sheet.SheetFields);
			breakText(_fieldText,_sheet);
			List<SheetField> listPieces=_sheet.SheetFields.FindAll(x => x==_fieldText || !hashSetBefore.Contains(x)).OrderBy(x => x.YPos).ToList();
			//Empty lines at the end of the text that come to stand behind a page's end are left out.
			while(listPieces.Count>1 && string.IsNullOrWhiteSpace(listPieces[listPieces.Count-1].FieldValue)) {
				_sheet.SheetFields.Remove(listPieces[listPieces.Count-1]);
				listPieces.RemoveAt(listPieces.Count-1);
				SetHeight(listPieces[listPieces.Count-1]);
			}
			SheetField fieldLast=listPieces[listPieces.Count-1];
			int pageEnd=GetPageEnd(_sheet,fieldLast.YPos);
			if(GetBottom(fieldLast,FACTOR_PAPER)+_heightClosing>pageEnd) {
				SheetField fieldLine=fieldLast.Copy();
				int start=GetStartOfLastLine(fieldLast);
				if(start>0) {
					fieldLine.FieldValue=fieldLast.FieldValue.Substring(start);
					SetHeight(fieldLine);
				}
				fieldLine.YPos=pageEnd+1;
				if(GetBottom(fieldLine,FACTOR_PAPER)+_heightClosing<=GetPageEnd(_sheet,fieldLine.YPos)) {//else the closing is higher than a page, and is broken as any other sheet
					if(start>0) {
						fieldLast.FieldValue=fieldLast.FieldValue.Substring(0,start);
						SetHeight(fieldLast);
						_sheet.SheetFields.Add(fieldLine);
						listPieces.Add(fieldLine);
						fieldLast=fieldLine;
					}
					else {
						fieldLast.YPos=fieldLine.YPos;
					}
				}
			}
			int bottom=GetBottom(fieldLast,_factor);
			_listBelow.ForEach(x => x.field.YPos=bottom+x.distance);
			SheetUtil.TrimEmptyEnd(_sheet);
			return listPieces;
		}

		private static int GetBottom(SheetField field,double factor) {
			return field.YPos+(int)Math.Ceiling(field.Height*factor);
		}

		///<summary>The last place above the bottom margin of the page that this one is on.</summary>
		private static int GetPageEnd(Sheet sheet,int yPos) {
			int pageEnd=sheet.HeightPage-60;//Sheets.SetPageMargin
			while(pageEnd<yPos) {
				pageEnd+=Math.Max(sheet.HeightPage-100,1);
			}
			return pageEnd;
		}

		private static Font GetFont(SheetField field) {
			return new Font(SheetFonts.GetFontNameForText(field.FontName,field.FieldValue),field.FontSize,field.FontIsBold ? FontStyle.Bold : FontStyle.Regular);
		}

		private static void SetHeight(SheetField field) {
			using Font font=GetFont(field);
			field.Height=GraphicsHelper.MeasureStringH(field.FieldValue,font,field.Width,int.MaxValue,field.TextAlign).Height;
		}

		///<summary>With the empty lines behind it. 0 when the text has only one line.</summary>
		private static int GetStartOfLastLine(SheetField field) {
			string text=field.FieldValue.TrimEnd();
			int start=text.LastIndexOfAny(new[] { '\r','\n' })+1;
			string paragraph=text.Substring(start);
			using Font font=GetFont(field);
			int startInParagraph=0;
			for(int i=1;i<=1000;i++) {
				int heightLines=(int)Math.Ceiling((i*font.GetHeight(96)+1)/0.96f);//MeasureStringH counts the letters that 96% of the height has room for
				int chars=GraphicsHelper.MeasureStringH(paragraph,font,field.Width,heightLines,field.TextAlign).Chars;
				if(chars>=paragraph.Length || chars<=startInParagraph) {
					break;
				}
				startInParagraph=chars;
			}
			return start+startInParagraph;
		}
	}
}
