// FB-4c (docs/specs/fb4-revisions.md, section 4.2): the image folders Attach Images shows, chosen in Setup > Definitions > Image Categories (each
// folder's "Show when attaching images to a claim"). Kept in the program's own settings (forksetting ClaimAttachImageCats: the folders' DefNums,
// comma-separated), not in Open Dental's definition row, so Open Dental's own uses of the folders do not change. None chosen: every folder shows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class ClaimAttachImageCats {
		public const string KEY_NAME="ClaimAttachImageCats";
		public const string LOG_PREFIX="Image folders shown when attaching images to a claim";
		///<summary>The most folders the setting keeps (the value stays far below ForkSettings.VALUE_LENGTH_MAX).</summary>
		public const int COUNT_MAX=500;

		///<summary>The folders in the stored value: positive numbers, each once, in their order; anything else skipped.</summary>
		public static List<long> Parse(string? value) {
			List<long> listDefNums=new List<long>();
			foreach(string part in (value??"").Split(',')) {
				if(long.TryParse(part.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out long defNum) && defNum>0 && !listDefNums.Contains(defNum)) {
					listDefNums.Add(defNum);
					if(listDefNums.Count==COUNT_MAX) {
						break;
					}
				}
			}
			return listDefNums;
		}

		///<summary>The stored value: the numbers, ascending, comma-separated; "" for none.</summary>
		public static string Format(IEnumerable<long> listDefNums) {
			return string.Join(",",listDefNums.Where(x => x>0).Distinct().OrderBy(x => x).Take(COUNT_MAX).Select(x => x.ToString(CultureInfo.InvariantCulture)));
		}

		///<summary>Whether a folder shows: every folder when none is chosen.</summary>
		public static bool IsShown(long defNum,IReadOnlyCollection<long> listChosen) {
			return listChosen.Count==0 || listChosen.Contains(defNum);
		}

		///<summary>The chosen folders, none when unset or unreadable. Never throws: Attach Images reads it as it opens.</summary>
		public static List<long> GetDefNums() {
			Meth.NoCheckMiddleTierRole();
			try {
				return Parse(ForkSettings.GetCachedOrDefault(KEY_NAME,""));
			}
			catch(Exception ex) {
				ex.DoNothing();
				return new List<long>();
			}
		}

		///<summary>The value with the folder chosen or not; the list itself when nothing changes.</summary>
		public static List<long> WithShown(IReadOnlyCollection<long> listChosen,long defNum,bool isShown) {
			List<long> listNew=listChosen.ToList();
			if(isShown && !listNew.Contains(defNum)) {
				listNew.Add(defNum);
			}
			if(!isShown) {
				listNew.Remove(defNum);
			}
			return listNew;
		}

		///<summary>Saves the folder's choice when it changed (the setting's log entry under Setup). True when something changed.</summary>
		public static bool SaveShown(long defNum,bool isShown) {
			Meth.NoCheckMiddleTierRole();
			List<long> listChosen=GetDefNums();
			return Save(listChosen,WithShown(listChosen,defNum,isShown));
		}

		///<summary>After two folders were merged: the one the images went to is chosen in place of the hidden one. True when something changed.</summary>
		public static bool ReplaceFolder(long defNumFrom,long defNumTo) {
			Meth.NoCheckMiddleTierRole();
			List<long> listChosen=GetDefNums();
			if(!listChosen.Contains(defNumFrom)) {
				return false;
			}
			return Save(listChosen,WithShown(WithShown(listChosen,defNumTo,true),defNumFrom,false));
		}

		private static bool Save(List<long> listChosen,List<long> listChosenNew) {
			Meth.NoCheckMiddleTierRole();
			string valueOld=Format(listChosen);
			string valueNew=Format(listChosenNew);
			if(valueNew==valueOld) {
				return false;
			}
			List<ForkSetting> listSettings=new List<ForkSetting> { new ForkSetting { SettingKey=KEY_NAME,SettingValue=valueNew } };
			return ForkSettings.Save(listSettings,EnumPermType.Setup,LOG_PREFIX).Count>0;
		}
	}
}
