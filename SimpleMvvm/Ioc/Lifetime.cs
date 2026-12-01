namespace Mzying2001.SimpleMvvm.Ioc
{
    /// <summary>
    /// Lifetime of the instance.
    /// </summary>
    public enum Lifetime
    {
        /// <summary>
        /// The first successful factory result is shared, including a null result.
        /// </summary>
        Singleton,

        /// <summary>
        /// The instance is created each time it is requested.
        /// </summary>
        Transient,
    }
}
