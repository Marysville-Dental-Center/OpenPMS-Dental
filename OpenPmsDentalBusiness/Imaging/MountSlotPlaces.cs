// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md, parity 29): where the slots and texts of a mount may be. Add puts a new slot above the mount, to be dragged into it; the
// OpenPMS API does not take one that is left there, so both layout windows name it and ask for that.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;

namespace OpenPmsDentalBusiness {
	///<summary>For the layout of a patient's mount (MountItem) and the mount layouts of Setup (MountItemDef).</summary>
	public static class MountSlotPlaces {
		public const string CodeOutside="slot_outside";

		///<summary>Whether a slot is above the mount or left of it, and was put there now. stored: its place as it was loaded, null for a new one. One that was stored there by an
		///earlier version and was not moved stops nothing.</summary>
		public static bool IsPutOutside(int xpos,int ypos,(int xpos,int ypos)? stored) {
			return xpos<0 && xpos!=stored?.xpos || ypos<0 && ypos!=stored?.ypos;
		}

		///<summary>Names the slot by the number that both windows draw in it, a text by its words.</summary>
		public static string GetTextOutside(int itemOrder,string? textShowing) {
			string name=string.IsNullOrEmpty(textShowing) ? Lans.g("MountSlotPlaces","Slot")+" #"+itemOrder.ToString(CultureInfo.InvariantCulture)
				: Lans.g("MountSlotPlaces","The text")+" \""+textShowing+"\"";
			return name+" "+Lans.g("MountSlotPlaces","is above or left of the mount. Please drag it into the mount, then save again.");
		}

		///<summary>Where a slot goes that is dragged to pos: inside the mount; at its edge when the slot is larger than the mount.</summary>
		public static int GetInside(int pos,int sizeSlot,int sizeMount) {
			return Math.Max(0,Math.Min(pos,sizeMount-sizeSlot));
		}
	}
}
