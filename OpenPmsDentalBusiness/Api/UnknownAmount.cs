// UnknownAmounts of the OpenPMS API's answers about ERAs: the names of an object's amounts that can't be read from the file. Each is 0 in the answer. The generated types ask here at every
// read, so that no window shows such a 0 or adds it up: the member throws, its ...IfKnown is null.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api {
	public static class UnknownAmount {
		public static bool IsKnown(string name,IReadOnlyCollection<string>? listUnknown) {
			if(listUnknown==null) {
				return true;
			}
			foreach(string nameUnknown in listUnknown) {
				if(string.Equals(nameUnknown,name,StringComparison.Ordinal)) {
					return false;
				}
			}
			return true;
		}

		public static T GetKnown<T>(T value,string name,IReadOnlyCollection<string>? listUnknown) {
			if(!IsKnown(name,listUnknown)) {
				throw new InvalidOperationException(name+" isn't known: the ERA has it in a form that can't be read. Ask "+name+"IfKnown.");
			}
			return value;
		}
	}
}
