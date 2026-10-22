namespace Opti.Core.Pooling
{
    public interface IPool<T> where T : class
    {
        int CountActive { get; }
        int CountInactive { get; }
        T Get();
        void Release(T item);
    }
}
