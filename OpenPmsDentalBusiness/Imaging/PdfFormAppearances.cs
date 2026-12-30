// CLAIM-FILES (docs/specs/claim-attach-files.md, section 3): what somebody filled in in a PDF's form is drawn from the picture that the field brings along (its appearance). A field without one shows its value only
// in a program that makes the picture itself; the OpenPMS API refuses such a file, and PDFium makes it for texts and choices, not for every ticked box. This finds such fields and, in a copy that is
// only drawn and never kept, gives a text a font that PDFium has and a ticked box a cross. An untrusted file: whatever is wrong with it is an answer, and the log gets no name and
// no value. No window, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace OpenPmsDentalBusiness {
	public enum PdfFormState {
		///<summary>It has no form, nothing is filled in, or all that is has its picture.</summary>
		Complete,
		///<summary>Something that is filled in has no picture, and PDFium makes it by itself: the form asks for it.</summary>
		MadeWhenDrawn,
		///<summary>Something that is filled in has no picture and would be drawn empty.</summary>
		Missing,
		///<summary>PDFsharp cannot read the file, so that nothing is known.</summary>
		NotKnown,
	}

	public static class PdfFormAppearances {
		///<summary>A field can stand below others; a file that goes round in a circle ends here.</summary>
		private const int DEPTH_MAX=32;
		private const int FLAG_HIDDEN=1<<1;
		private const int FLAG_RADIO=1<<15;
		private const int FLAG_PUSH_BUTTON=1<<16;
		private const string OFF="/Off";
		private const string FONT="/Helv";
		private const string LOG_DIRECTORY="ClaimAttach";
		///<summary>The font's name in a field's default appearance: "/Helv 12 Tf 0 g".</summary>
		private static readonly Regex _regexFont=new Regex(@"(/[^\s/\[\]()<>{}%]+)\s+[-+]?[\d.]+\s+Tf\b",RegexOptions.CultureInvariant);

		///<summary>logContext: an ID, never a file name.</summary>
		public static PdfFormState GetState(byte[] arrayBytes,string logContext) {
			try {
				PdfSharpSetup.Init();
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				using PdfDocument pdfDocument=PdfReader.Open(memoryStream,PdfDocumentOpenMode.Import);
				List<PdfDictionary> listWidgets=FindMissing(pdfDocument);
				if(listWidgets.Count==0) {
					return PdfFormState.Complete;
				}
				PdfDictionary pdfDictionaryForm=GetForm(pdfDocument)!;
				bool isAsked=GetItem(pdfDictionaryForm,"/NeedAppearances") is PdfBoolean pdfBoolean && pdfBoolean.Value;
				return isAsked && listWidgets.All(x => IsSignature(x) || (IsTyped(x) && !x.Elements.ContainsKey("/AP") && GetFont(x,pdfDictionaryForm)!="")) ? PdfFormState.MadeWhenDrawn : PdfFormState.Missing;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//PDFsharp throws many kinds for a file that is not as it expects
				Log("read",logContext,ex);
				return PdfFormState.NotKnown;
			}
		}

		///<summary>A copy to draw, in which nothing that is filled in is without its picture. Null: it cannot be made, for one because the file does not let itself be changed.</summary>
		public static byte[]? MakeCopyToDraw(byte[] arrayBytes,string logContext) {
			try {
				PdfSharpSetup.Init();
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				using PdfDocument pdfDocument=PdfReader.Open(memoryStream,PdfDocumentOpenMode.Modify);
				PdfDictionary? pdfDictionaryForm=GetForm(pdfDocument);
				if(pdfDictionaryForm==null) {
					return null;
				}
				foreach(PdfDictionary pdfDictionaryWidget in FindMissing(pdfDocument).Where(x => !IsSignature(x))) {
					pdfDictionaryWidget.Elements.Remove("/AP");//one without a picture would keep PDFium from making it
					if(IsTyped(pdfDictionaryWidget)) {
						SetFont(pdfDocument,pdfDictionaryForm,pdfDictionaryWidget);
						continue;
					}
					AddCross(pdfDocument,pdfDictionaryWidget);
				}
				//Not NeedAppearances: PDFium makes the pictures that are missing anyway, and with it would make those that the other fields have anew.
				using MemoryStream memoryStreamOut=new MemoryStream();
				pdfDocument.Save(memoryStreamOut,closeStream:false);
				return memoryStreamOut.ToArray();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log("changed",logContext,ex);
				return null;
			}
		}

		private static void Log(string what,string logContext,Exception ex) {
			Logger.WriteLine("CLAIM-FILES: the form of a PDF could not be "+what+" ("+logContext+"): "+ex.GetType().Name,LOG_DIRECTORY);
		}

		#region The fields
		private static PdfDictionary? GetForm(PdfDocument pdfDocument) {
			return pdfDocument.Internals.Catalog.Elements.GetDictionary("/AcroForm");
		}

		///<summary>The places on the pages where something that is filled in has no picture.</summary>
		private static List<PdfDictionary> FindMissing(PdfDocument pdfDocument) {
			List<PdfDictionary> listWidgets=new List<PdfDictionary>();
			if(GetForm(pdfDocument)==null) {
				return listWidgets;
			}
			for(int i=0;i<pdfDocument.PageCount;i++) {
				PdfArray? pdfArray=pdfDocument.Pages[i].Elements.GetArray("/Annots");
				for(int j=0;pdfArray!=null && j<pdfArray.Elements.Count;j++) {
					PdfDictionary? pdfDictionary=pdfArray.Elements.GetDictionary(j);
					if(pdfDictionary!=null && GetText(GetItem(pdfDictionary,"/Subtype"))=="/Widget" && (GetNumber(GetItem(pdfDictionary,"/F"))&FLAG_HIDDEN)==0
						&& IsFilledIn(pdfDictionary) && !HasAppearance(pdfDictionary))
					{
						listWidgets.Add(pdfDictionary);
					}
				}
			}
			return listWidgets;
		}

		private static bool IsTyped(PdfDictionary pdfDictionaryWidget) {
			string kind=GetText(GetInherited(pdfDictionaryWidget,"/FT"));
			return kind=="/Tx" || kind=="/Ch";
		}

		private static bool IsSignature(PdfDictionary pdfDictionaryWidget) {
			return GetText(GetInherited(pdfDictionaryWidget,"/FT"))=="/Sig";
		}

		private static bool IsFilledIn(PdfDictionary pdfDictionaryWidget) {
			PdfItem? pdfItem=GetInherited(pdfDictionaryWidget,"/V");
			switch(GetText(GetInherited(pdfDictionaryWidget,"/FT"))) {
				case "/Tx":
				case "/Ch":
					return pdfItem is PdfArray pdfArray ? pdfArray.Elements.Count>0 : pdfItem is PdfDictionary || GetText(pdfItem)!="";//a long text can be a stream
				case "/Sig":
					return pdfItem!=null;
				case "/Btn":
					int flags=GetNumber(GetInherited(pdfDictionaryWidget,"/Ff"));
					if((flags&FLAG_PUSH_BUTTON)!=0) {
						return false;
					}
					string state=GetBoxState(pdfDictionaryWidget);
					return state!="" && state!=OFF;
				default:
					return false;
			}
		}

		///<summary>A box's or a radio button's state by its name, "/Yes" for example.</summary>
		private static string GetBoxState(PdfDictionary pdfDictionaryWidget) {
			string state=GetText(GetItem(pdfDictionaryWidget,"/AS"));
			if(state=="" && (GetNumber(GetInherited(pdfDictionaryWidget,"/Ff"))&FLAG_RADIO)==0) {
				state=GetText(GetInherited(pdfDictionaryWidget,"/V"));
			}
			return state;
		}

		private static bool HasAppearance(PdfDictionary pdfDictionaryWidget) {
			if(!(pdfDictionaryWidget.Elements.GetDictionary("/AP")?.Elements.GetObject("/N") is PdfDictionary pdfDictionary)) {
				return false;
			}
			if(pdfDictionary.Stream!=null) {
				return GetText(GetInherited(pdfDictionaryWidget,"/FT"))!="/Btn";//a box has one picture for each state; PDFium does not draw one that is for all
			}
			string state=GetText(GetItem(pdfDictionaryWidget,"/AS"));//one picture for each state
			return state=="" ? pdfDictionary.Elements.Count>0 : pdfDictionary.Elements.GetObject(state)!=null;
		}
		#endregion The fields

		#region The pictures
		///<summary>The font that the field's text is written with, "" when neither it nor the form names one.</summary>
		private static string GetFont(PdfDictionary pdfDictionaryWidget,PdfDictionary pdfDictionaryForm) {
			string appearance=GetText(GetInherited(pdfDictionaryWidget,"/DA"));
			return _regexFont.Match(appearance!="" ? appearance : GetText(GetItem(pdfDictionaryForm,"/DA"))).Groups[1].Value;
		}

		///<summary>PDFium writes a text with the field's font, by its name among the form's fonts.</summary>
		private static void SetFont(PdfDocument pdfDocument,PdfDictionary pdfDictionaryForm,PdfDictionary pdfDictionaryWidget) {
			string font=GetFont(pdfDictionaryWidget,pdfDictionaryForm);
			if(font=="") {
				font=FONT;
				pdfDictionaryWidget.Elements.SetString("/DA",FONT+" 0 Tf 0 g");//0: as large as the field has room for
			}
			PdfDictionary pdfDictionaryFonts=GetOrAdd(pdfDocument,GetOrAdd(pdfDocument,pdfDictionaryForm,"/DR"),"/Font");
			if(pdfDictionaryFonts.Elements.GetDictionary(font)!=null) {
				return;
			}
			PdfDictionary pdfDictionaryFont=new PdfDictionary(pdfDocument);
			pdfDictionaryFont.Elements.SetName("/Type","/Font");
			pdfDictionaryFont.Elements.SetName("/Subtype","/Type1");
			pdfDictionaryFont.Elements.SetName("/BaseFont","/Helvetica");
			pdfDictionaryFont.Elements.SetName("/Encoding","/WinAnsiEncoding");
			pdfDocument.Internals.AddObject(pdfDictionaryFont);
			pdfDictionaryFonts.Elements.SetReference(font,pdfDictionaryFont);
		}

		private static PdfDictionary GetOrAdd(PdfDocument pdfDocument,PdfDictionary pdfDictionary,string key) {
			PdfDictionary? pdfDictionaryFound=pdfDictionary.Elements.GetDictionary(key);
			if(pdfDictionaryFound==null) {
				pdfDictionaryFound=new PdfDictionary(pdfDocument);
				pdfDictionary.Elements.SetObject(key,pdfDictionaryFound);
			}
			return pdfDictionaryFound;
		}

		private static void AddCross(PdfDocument pdfDocument,PdfDictionary pdfDictionaryWidget) {
			PdfRectangle pdfRectangle=pdfDictionaryWidget.Elements.GetRectangle("/Rect");
			double width=Math.Abs(pdfRectangle.X2-pdfRectangle.X1);
			double height=Math.Abs(pdfRectangle.Y2-pdfRectangle.Y1);
			string ToText(double number) => number.ToStringNetFx("0.###",CultureInfo.InvariantCulture);
			PdfDictionary pdfDictionaryCross=new PdfDictionary(pdfDocument);
			pdfDictionaryCross.Elements.SetName("/Type","/XObject");
			pdfDictionaryCross.Elements.SetName("/Subtype","/Form");
			pdfDictionaryCross.Elements.SetObject("/BBox",new PdfArray(pdfDocument,new PdfReal(0),new PdfReal(0),new PdfReal(width),new PdfReal(height)));
			pdfDictionaryCross.CreateStream(Encoding.ASCII.GetBytes("q 0 0 0 RG "+ToText(Math.Max(1,Math.Min(width,height)/10))+" w 0 0 m "+ToText(width)+" "+ToText(height)+" l 0 "+ToText(height)+" m "
				+ToText(width)+" 0 l S Q"));
			pdfDocument.Internals.AddObject(pdfDictionaryCross);
			string state=GetBoxState(pdfDictionaryWidget);
			PdfDictionary pdfDictionaryStates=new PdfDictionary(pdfDocument);
			pdfDictionaryStates.Elements.SetReference(state,pdfDictionaryCross);
			PdfDictionary pdfDictionaryAppearance=new PdfDictionary(pdfDocument);
			pdfDictionaryAppearance.Elements.SetObject("/N",pdfDictionaryStates);
			pdfDictionaryWidget.Elements.SetObject("/AP",pdfDictionaryAppearance);
			pdfDictionaryWidget.Elements.SetName("/AS",state);
		}
		#endregion The pictures

		#region What a dictionary has
		///<summary>Null for what is not there and for what the file says is null.</summary>
		private static PdfItem? GetItem(PdfDictionary pdfDictionary,string key) {
			PdfItem? pdfItem=pdfDictionary.Elements[key];
			if(pdfItem is PdfSharp.Pdf.Advanced.PdfReference pdfReference) {
				pdfItem=pdfReference.Value;
			}
			return pdfItem is PdfNull || pdfItem is PdfNullObject ? null : pdfItem;
		}

		///<summary>The field's own, or that of the field above it.</summary>
		private static PdfItem? GetInherited(PdfDictionary pdfDictionary,string key) {
			PdfDictionary? pdfDictionaryNow=pdfDictionary;
			for(int i=0;i<DEPTH_MAX && pdfDictionaryNow!=null;i++) {
				PdfItem? pdfItem=GetItem(pdfDictionaryNow,key);
				if(pdfItem!=null) {
					return pdfItem;
				}
				pdfDictionaryNow=pdfDictionaryNow.Elements.GetDictionary("/Parent");
			}
			return null;
		}

		///<summary>A text, or a name with its slash; "" for anything else.</summary>
		private static string GetText(PdfItem? pdfItem) {
			switch(pdfItem) {
				case PdfString pdfString: return pdfString.Value;
				case PdfStringObject pdfStringObject: return pdfStringObject.Value;
				case PdfName pdfName: return pdfName.Value;
				case PdfNameObject pdfNameObject: return pdfNameObject.Value;
				default: return "";
			}
		}

		private static int GetNumber(PdfItem? pdfItem) {
			switch(pdfItem) {
				case PdfInteger pdfInteger: return pdfInteger.Value;
				case PdfIntegerObject pdfIntegerObject: return pdfIntegerObject.Value;
				default: return 0;
			}
		}
		#endregion What a dictionary has
	}
}
