using System;

namespace OpenPmsDentalBusiness{

	///<summary>Some program links (bridges), have properties that need to be set.  The property names are always hard coded.  User can change the value.  The property is usually retrieved based on its name.</summary>
	[Serializable]
	[CrudTable(IsSynchable=true,HasBatchWriteMethods=true)]
	public class ProgramProperty:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long ProgramPropertyNum;
		///<summary>FK to program.ProgramNum</summary>
		public long ProgramNum;
		///<summary>The description or prompt for this property.  Blank for workstation overrides of program path.
		///Many bridges use this description as an "internal description". This way it can act like a FK in order to look up this particular property.  Users cannot edit.</summary>
		public string PropertyDesc;
		///<summary>The value. Could contain FK to other tables.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string PropertyValue {
			get { return GetIfKnown(_propertyValue,nameof(PropertyValue),PropertyDesc); }
			set { _propertyValue=value; }
		}
		[ColumnField(nameof(PropertyValue))]
		private string _propertyValue;
		///<summary>The human-readable name of the computer on the network (not the IP address).  Only used when overriding program path.  Blank for typical Program Properties.</summary>
		public string ComputerName;
		///<summary>FK to clinic.ClinicNum.  This is only used by a few bridges.  Set to 0 for most bridges.</summary>
		public long ClinicNum;
		///<summary>Is true if the program property is sensitive information that would need to be masked in the UI. False by default.</summary>
		public bool IsMasked;
		///<summary>Is true if the program property is a high security property. False by default.</summary>
		public bool IsHighSecurity;
		///<summary>False for a value that the OpenPMS API did not tell (a credential, or a high security setting for a user who may not see it) and that nobody typed since. Reading it is an error then
		///(ColumnNotKnownException): it is not an empty one, and whether anything is entered is not known here.</summary>
		public bool IsValueTold() {
			return !Api.Rows.ApiLeftOut.IsNotKnown(this,nameof(PropertyValue));
		}

		///<summary>The value to store, also when it is empty: then it is known, and empties what is stored.</summary>
		public void SetValueTyped(string value) {
			_propertyValue=value;
			SetColumnsNotKnown(Array.Empty<string>());
		}

		///<summary>The other row's value, or that it was not told.</summary>
		internal void TakeValue(ProgramProperty programProperty) {
			_propertyValue=programProperty._propertyValue;
			TakeColumnsNotKnown(programProperty);
		}

		///<summary>Returns a copy of this program property.</summary>
		public ProgramProperty Copy() {
			return (ProgramProperty)MemberwiseClone();
		}
	}


}










