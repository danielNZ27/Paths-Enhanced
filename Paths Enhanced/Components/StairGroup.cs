using Colossal.Serialization.Entities;
using Unity.Entities;

namespace Automatic_Stairs
{
    // Membership is independent of appearance and of runtime entity indices.
    // Removing any one edge (including the first one selected) keeps the rest.
    public struct StairGroup : IComponentData, ISerializable
    {
        public long Id;

        internal static StairGroup Create() => new StairGroup {
            Id = System.BitConverter.ToInt64(System.Guid.NewGuid().ToByteArray(), 0)
        };

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter => writer.Write(Id);
        public void Deserialize<TReader>(TReader reader) where TReader : IReader => reader.Read(out Id);
    }
}
