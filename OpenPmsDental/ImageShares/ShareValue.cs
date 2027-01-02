// What the windows of ImageShares know is never changed in place: each change makes another one, and two with the same content are the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Reflection;

namespace OpenPmsDental.ImageShares {
	///<summary>The properties are set where it is made, or in With; nowhere else. They are compared by their own Equals: numbers, texts, dates and other ShareValues.</summary>
	public abstract class ShareValue<T> where T:ShareValue<T> {
		private static readonly PropertyInfo[] _arrayPropertyInfos=typeof(T).GetProperties(BindingFlags.Instance|BindingFlags.Public);

		///<summary>A copy with the change that actionChange makes to it.</summary>
		public T With(Action<T> actionChange) {
			T copy=(T)MemberwiseClone();
			actionChange(copy);
			return copy;
		}

		public override bool Equals(object? obj) {
			return obj is T other && _arrayPropertyInfos.All(x => Equals(x.GetValue(this),x.GetValue(other)));
		}

		public override int GetHashCode() {
			HashCode hashCode=new HashCode();
			foreach(PropertyInfo propertyInfo in _arrayPropertyInfos) {
				hashCode.Add(propertyInfo.GetValue(this));
			}
			return hashCode.ToHashCode();
		}

		///<summary>For a test's message. Never into a log: it has words for a patient.</summary>
		public override string ToString() {
			return typeof(T).Name+" { "+string.Join(", ",_arrayPropertyInfos.Select(x => x.Name+"="+x.GetValue(this)))+" }";
		}
	}
}
