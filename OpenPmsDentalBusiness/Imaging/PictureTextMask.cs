// PII-MASK (docs/specs/private-fields-on-screens.md, section 2c): the texts of a mount and those written onto an image or a mount, on the screen, for a user who may not see birth dates or Social Security
// numbers. What is stored, printed, exported, copied or sent is whole.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {
	///<summary>By the right alone, since a picture has no View. A text that somebody typed is masked by the patient's own values, however they are written, and by pattern (DOB: ..., SSN ...); a field of a
	///mount's text ([Birthdate], [SSN]) by its mask. The OpenPMS API does not tell the values to such a user: then by shape, every full date and whatever looks like a number (PrivateShapes). Masking asks nothing, so
	///it can be done at each drawing.</summary>
	public sealed class PictureTextMask {
		private static readonly Regex _regexFieldBirthdate=new Regex(@"\[Birthdate\]",RegexOptions.IgnoreCase);
		private static readonly Regex _regexFieldBirthdateDigits=new Regex(@"\[Birthdate_yyyyMMdd\]",RegexOptions.IgnoreCase);
		private static readonly Regex _regexFieldSsn=new Regex(@"\[SSN\]",RegexOptions.IgnoreCase);
		private readonly Patient? _patient;
		private readonly bool _isBirthdateHidden;
		private readonly bool _isSsnHidden;
		private readonly ConcurrentDictionary<string,string> _dictShown=new ConcurrentDictionary<string,string>(StringComparer.Ordinal);
		///<summary>Null when they are not known.</summary>
		private readonly Tuple<HashSet<string>,HashSet<DateTime>>? _values;

		///<summary>patient null: nobody knows whose picture it is, so by shape too.</summary>
		public PictureTextMask(Patient? patient,bool isBirthdateHidden,bool isSsnHidden) {
			_patient=patient;
			_isBirthdateHidden=isBirthdateHidden;
			_isSsnHidden=isSsnHidden;
			if(patient!=null && (!isBirthdateHidden || patient.IsBirthdateTold) && (!isSsnHidden || !patient.IsSsnMasked)) {
				_values=GetValues(patient);
			}
		}

		public static PictureTextMask ForUser(Patient? patient) {
			return new PictureTextMask(patient,!Security.IsAuthorized(EnumPermType.PatientDOBView,true),!Security.IsAuthorized(EnumPermType.PatientSSNView,true));
		}

		public bool IsHiding => _isBirthdateHidden || _isSsnHidden;

		///<summary>Whether it was made for this patient's object and for the rights as they are now.</summary>
		public bool IsFor(Patient? patient) {
			return ReferenceEquals(patient,_patient) && _isBirthdateHidden==!Security.IsAuthorized(EnumPermType.PatientDOBView,true)
				&& _isSsnHidden==!Security.IsAuthorized(EnumPermType.PatientSSNView,true);
		}

		private Tuple<HashSet<string>,HashSet<DateTime>> GetValues(Patient patient) {
			HashSet<string> hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
			HashSet<DateTime> hashSetDates=new HashSet<DateTime>();
			if(_isSsnHidden) {
				string digits=Regex.Replace(patient.SSN??"","[^0-9]","");
				if(digits.Length==9) {
					hashSetNumbers.Add(digits);
				}
			}
			if(_isBirthdateHidden && patient.Birthdate.Year>1880) {
				hashSetDates.Add(patient.Birthdate.Date);
			}
			return Tuple.Create(hashSetNumbers,hashSetDates);
		}

		private static bool HasDigit(string? text) {
			return text!=null && text.Any(x => x>='0' && x<='9');
		}

		///<summary>A text as somebody typed it. The same string when nothing in it is hidden.</summary>
		public string GetShown(string? text) {
			if(!IsHiding || !HasDigit(text)) {
				return text??"";
			}
			//Line by line: in a report the date below the word DOB is the birth date; below a line of a picture's text stands another thing.
			return _dictShown.GetOrAdd(text!,x => {
				if(_values==null) {
					x=PrivateShapes.Mask(x,_isBirthdateHidden,_isSsnHidden);
				}
				string shown=string.Join("\n",x.Split('\n').Select(y => MessageTextShown.GetShown(y,_isBirthdateHidden,_isSsnHidden)));
				return _values==null ? shown : MessageTextShown.MaskValues(shown,_values.Item1,_values.Item2);
			});
		}

		///<summary>What somebody wrote onto a picture. The words of an image analysis service are about the picture alone and stay.</summary>
		public string GetShown(ImageDraw imageDraw) {
			return imageDraw.ImageAnnotVendor==EnumImageAnnotVendor.OpenDental ? GetShown(imageDraw.GetTextString()) : imageDraw.GetTextString();
		}

		///<summary>The text of a mount before its fields are filled in: the two private ones have their masks.</summary>
		public string GetShownWithFields(string? text) {
			string shown=GetShown(text);
			//The OpenPMS API tells the values to nobody while the practice masks them on its screens (the two preferences): then the mask too, not the field's name.
			if((_patient!=null && !_patient.IsBirthdateTold) || (_isBirthdateHidden && (_patient==null || _patient.Birthdate.Year>1880))) {//a patient without one has it as before
				string mask=Patients.DOBFormatHelper(_patient!=null && _patient.IsBirthdateTold ? _patient.Birthdate : new DateTime(2000,12,31),true);
				shown=_regexFieldBirthdate.Replace(shown,x => mask);
				shown=_regexFieldBirthdateDigits.Replace(shown,x => "xxxxxxxx");
			}
			if(_isSsnHidden || (_patient!=null && _patient.IsSsnMasked)) {
				string mask=_patient==null ? "xxx-xx-xxxx" : Patients.SSNFormatHelper(_patient.IsSsnMasked ? _patient.SsnShown : _patient.SSN,true);
				shown=_regexFieldSsn.Replace(shown,x => mask);
			}
			return shown;
		}

		///<summary>Whether the mount's text names a value that this patient's object is without: paper asks for it (HiddenValuesFor.Paper).</summary>
		public static bool IsValueMissing(string? text,Patient? patient) {
			return patient!=null && text!=null && ((!patient.IsBirthdateTold && (_regexFieldBirthdate.IsMatch(text) || _regexFieldBirthdateDigits.IsMatch(text))) || (patient.IsSsnMasked && _regexFieldSsn.IsMatch(text)));
		}

		///<summary>For a picture that is made for the screen. Copies where something is hidden; the rows stay as they are.</summary>
		public List<ImageDraw> GetShown(List<ImageDraw> listImageDraws) {
			return listImageDraws.ConvertAll(x => {
				string text=x.DrawType==ImageDrawType.Text ? x.GetTextString() : "";
				string shown=text=="" ? "" : GetShown(x);
				if(shown==text) {
					return x;
				}
				ImageDraw imageDraw=x.Copy();
				imageDraw.DrawText=x.DrawText.Substring(0,x.DrawText.IndexOf(';')+1)+shown;
				return imageDraw;
			});
		}

		public List<MountItem> GetShown(List<MountItem> listMountItems) {
			return listMountItems.ConvertAll(x => {
				string shown=GetShownWithFields(x.TextShowing);
				if(shown==(x.TextShowing??"")) {
					return x;
				}
				MountItem mountItem=x.Copy();
				mountItem.TextShowing=shown;
				return mountItem;
			});
		}

		///<summary>patient null: read when a text needs one, so for a window that reads its picture itself, or on a background thread.</summary>
		public static PictureTextMask ReadForUser(Patient? patient,long patNum,IEnumerable<string?> enumerableTexts) {
			PictureTextMask pictureTextMask=ForUser(patient);
			//Through the OpenPMS API the patient's row has only the masks for this user, which a field alone needs.
			if(patient!=null || !pictureTextMask.IsHiding || !enumerableTexts.Any(x => (x??"").Contains('[') || (HasDigit(x) && !PatientRows.IsOn()))) {
				return pictureTextMask;
			}
			return ForUser(Patients.GetPat(patNum));
		}
	}
}
