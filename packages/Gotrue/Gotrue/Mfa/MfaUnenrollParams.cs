namespace Supabase.Gotrue.Mfa
{
	/// <summary>
	/// Identifies the MFA factor to remove from the signed-in user.
	/// </summary>
	public class MfaUnenrollParams
	{
		/// <summary>
		/// The id of the factor to remove.
		/// </summary>
		public string FactorId { get; set; }
	}
}