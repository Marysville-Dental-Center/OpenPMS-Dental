// A prescription stays on one paper: a long name or address on it grows only into the free room above what is prescribed, and a sheet whose signature would leave the drug's paper is refused.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class SheetPrescriptionRoom {
		///<summary>A field's box is a little higher than its letters: this much of it may stand in the next field's.</summary>
		private const int OVERLAP_ALLOWED=1;

		///<summary>A sheet with a signature for what is prescribed on it. The instructions for a patient are a letter.</summary>
		private static bool HasPrescription(Sheet sheet) {
			return sheet.SheetType.In(SheetTypeEnum.Rx,SheetTypeEnum.RxMulti);
		}

		///<summary>True for the names and addresses of a prescription: they never push down the drug, the directions or the signature, nor another prescription on the same sheet.</summary>
		public static bool IsLimited(Sheet sheet,SheetField field) {
			return HasPrescription(sheet) && SheetTextFit.IsNameOfPrescription(field) && field.GrowthBehavior.In(GrowthBehaviorEnum.DownLocal,GrowthBehaviorEnum.DownGlobal);
		}

		///<summary>Moves the names and addresses below the field down as far as it needs and nothing else is in the way. Returns how much the field may grow; its height is the caller's to set.</summary>
		public static int MakeRoom(Sheet sheet,SheetField field,int amountOfGrowth) {
			for(int amount=amountOfGrowth;amount>0;amount--) {
				Dictionary<SheetField,int>? dictionaryYPos=FindMoved(sheet,field,amount);
				if(dictionaryYPos==null) {
					continue;
				}
				foreach(KeyValuePair<SheetField,int> keyValuePair in dictionaryYPos) {
					keyValuePair.Key.YPos=keyValuePair.Value;
				}
				return amount;
			}
			return 0;
		}

		///<summary>Where the fields go to when the field grows by this much. Null: something is in the way that has to stay.</summary>
		private static Dictionary<SheetField,int>? FindMoved(Sheet sheet,SheetField field,int amountOfGrowth) {
			Dictionary<SheetField,int> dictionaryYPos=new Dictionary<SheetField,int>();
			Queue<(SheetField field,int bottom)> queue=new Queue<(SheetField field,int bottom)>();
			queue.Enqueue((field,field.YPos+field.Height+amountOfGrowth));
			while(queue.Count>0) {
				(SheetField fieldAbove,int bottom)=queue.Dequeue();
				if(bottom>sheet.HeightPage) {
					return null;
				}
				foreach(SheetField fieldBelow in sheet.SheetFields.Where(x => x!=field && IsBelow(x,fieldAbove) && IsSeen(x))) {
					int yPos=dictionaryYPos.TryGetValue(fieldBelow,out int yPosMoved) ? yPosMoved : fieldBelow.YPos;
					if(yPos>=bottom) {
						continue;
					}
					if(!SheetTextFit.IsNameOfPrescription(fieldBelow)) {
						if(yPos>=bottom-OVERLAP_ALLOWED) {
							continue;
						}
						return null;
					}
					foreach(SheetField fieldMoved in FindLabels(sheet,fieldBelow).Append(fieldBelow)) {
						dictionaryYPos[fieldMoved]=bottom;
						queue.Enqueue((fieldMoved,bottom+fieldMoved.Height));
					}
				}
			}
			return dictionaryYPos;
		}

		///<summary>What stands in the same column further down. What overlaps already, as a picture behind the text does, is not below.</summary>
		private static bool IsBelow(SheetField field,SheetField fieldAbove) {
			return field.YPos>fieldAbove.YPos && field.YPos>=fieldAbove.YPos+fieldAbove.Height-OVERLAP_ALLOWED
				&& GetLeft(field)<GetRight(fieldAbove) && GetRight(field)>GetLeft(fieldAbove);
		}

		private static int GetLeft(SheetField field) {
			return Math.Min(field.XPos,field.XPos+field.Width);//a line can go to the left
		}

		private static int GetRight(SheetField field) {
			return Math.Max(field.XPos,field.XPos+field.Width);
		}

		private static bool IsSeen(SheetField field) {
			if(field.FieldType.In(SheetFieldType.Drawing,SheetFieldType.MobileHeader,SheetFieldType.Parameter)) {
				return false;
			}
			return !field.FieldType.In(SheetFieldType.OutputText,SheetFieldType.StaticText) || !string.IsNullOrWhiteSpace(field.FieldValue);
		}

		///<summary>The words before a name or address on its line, such as "City:". They go with it.</summary>
		private static List<SheetField> FindLabels(Sheet sheet,SheetField field) {
			List<SheetField> listBefore=sheet.SheetFields.FindAll(x => x.YPos==field.YPos && x.XPos<field.XPos && x.FieldType.In(SheetFieldType.OutputText,SheetFieldType.StaticText));
			return listBefore.FindAll(x => x.FieldType==SheetFieldType.StaticText && !listBefore.Exists(y => y.FieldType==SheetFieldType.OutputText && y.XPos>x.XPos));
		}

		///<summary>For a sheet that is laid out (SheetUtil.CalculateHeights): false when a prescription would not stand on one paper with its signature.</summary>
		public static bool IsOnOnePaper(Sheet sheet) {
			if(sheet.SheetType==SheetTypeEnum.RxMulti) {
				return Sheets.CalculatePageCount(sheet,new Margins(0,0,40,60))==1 || IsEachPlaceOnOnePage(sheet);
			}
			//A sheet with one prescription has only one page: what is below its end is lost. SheetTextFit finds the texts.
			return sheet.SheetType!=SheetTypeEnum.Rx || !sheet.SheetFields.Exists(x => x.IsPushedDown && IsForSignature(sheet,x) && x.YPos+x.Height>sheet.HeightPage);
		}

		///<summary>For a practice's own layout with several pages: each place has all that is numbered as its own on one page, and every line or box for a signature is on the page of the place that it stands in. In doubt false: a layout
		///that is refused can be changed, a loose signature cannot be called back.</summary>
		private static bool IsEachPlaceOnOnePage(Sheet sheet) {
			List<Place> listPlaces=new List<Place>();
			for(int i=1;i<=6;i++) {
				string number=i==1 ? "" : i.ToString(CultureInfo.InvariantCulture);
				List<SheetField> listFields=sheet.SheetFields.FindAll(x => x.FieldType==SheetFieldType.OutputText && IsOfPlace(x.FieldName??"",number) && IsSeen(x));
				SheetField? fieldDrug=listFields.Find(x => x.FieldName=="Drug"+number);
				if(fieldDrug==null) {
					continue;//no such place; an unused one says VOID there
				}
				int page=GetPage(sheet,fieldDrug.YPos);
				if(listFields.Exists(x => GetPage(sheet,x.YPos)!=page || GetPage(sheet,x.YPos+x.Height-1)!=page)) {
					return false;
				}
				listPlaces.Add(new Place(listFields,fieldDrug,page));
			}
			HashSet<Place> hashSetSigned=new HashSet<Place>();
			foreach(SheetField field in sheet.SheetFields.Where(x => IsForSignature(sheet,x))) {
				Place? place=listPlaces.Where(x => x.Top<=field.YPos && x.Left<GetRight(field) && x.Right>GetLeft(field)).OrderByDescending(x => x.Top).FirstOrDefault();
				if(place==null || place.Page!=GetPage(sheet,field.YPos) || place.Page!=GetPage(sheet,field.YPos+Math.Max(field.Height-1,0))) {
					return false;
				}
				if(field.IsPushedDown && field.YPos<place.FieldDrug.YPos && !place.IsPushedDown) {
					return false;//the line of the place above, pushed into the head of this one
				}
				if(field.YPos>place.FieldDrug.YPos) {
					hashSetSigned.Add(place);//a line above the drug is the head's
				}
			}
			//One line for all of them, or a fixed text to sign on, would leave a paper with a drug that nobody signed. An unused place is filled with a large VOID.
			return listPlaces.Count>0 && listPlaces.All(x => hashSetSigned.Contains(x) || x.FieldDrug.GrowthBehavior==GrowthBehaviorEnum.FillDown);
		}

		private static bool IsOfPlace(string fieldName,string number) {
			return number=="" ? fieldName!="" && !char.IsDigit(fieldName[fieldName.Length-1]) : fieldName.EndsWith(number,StringComparison.Ordinal);
		}

		///<summary>As SheetDrawingJob.FieldOnCurPageHelper: what stands above the first page's margin is on the first page.</summary>
		private static int GetPage(Sheet sheet,int yPos) {
			return Math.Max(yPos-40,0)/Math.Max(sheet.HeightPage-100,1);
		}

		///<summary>One prescription's part of the sheet.</summary>
		private sealed class Place {
			public readonly SheetField FieldDrug;
			public readonly int Page;
			public readonly int Top;
			public readonly int Left;
			public readonly int Right;
			///<summary>The topmost of its fields was pushed down.</summary>
			public readonly bool IsPushedDown;

			public Place(List<SheetField> listFields,SheetField fieldDrug,int page) {
				SheetField fieldTop=listFields.OrderBy(x => x.YPos).First();
				FieldDrug=fieldDrug;
				Page=page;
				Top=fieldTop.YPos;
				Left=listFields.Min(x => GetLeft(x));
				Right=listFields.Max(x => GetRight(x));
				IsPushedDown=fieldTop.IsPushedDown;
			}
		}

		///<summary>A box for a signature, or a line to sign on: a line across the whole sheet is its border.</summary>
		private static bool IsForSignature(Sheet sheet,SheetField field) {
			return field.FieldType.In(SheetFieldType.SigBox,SheetFieldType.SigBoxPractice)
				|| (field.FieldType==SheetFieldType.Line && field.Height==0 && Math.Abs(field.Width)<sheet.WidthPage*3/4);
		}

		///<summary>Why such a sheet is not printed, and what to do. It names nobody, so it may go into a log.</summary>
		public static string GetTextRefused(SheetTypeEnum sheetType,bool isPdf) {
			if(sheetType==SheetTypeEnum.RxMulti) {
				return Lans.g("SheetTextFit",isPdf ? "The PDF of the prescriptions is not made, because a signature would stand on another page than its drug."
						: "The prescriptions are not printed, because a signature would stand on another paper than its drug.")+"\r\n\r\n"
					+Lans.g("SheetTextFit","Print them one by one. Or have the sheet laid out with more room in Setup, Forms and Notes, Sheets.");
			}
			return Lans.g("SheetTextFit",isPdf ? "The PDF of the prescription is not made, because the signature would be missing: the text above it is too long for the page."
					: "The prescription is not printed, because the signature would be missing: the text above it is too long for the paper.")+"\r\n\r\n"
				+Lans.g("SheetTextFit","Shorten the text, or have the sheet laid out with more room in Setup, Forms and Notes, Sheets. Then try again.");
		}
	}
}
