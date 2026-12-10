namespace BillionCansFactory.Factory
{
    /// <summary>
    /// Contract every factory machine implements (guide sections 12 & 23).
    /// Machines never reference each other directly; they are linked only
    /// through MachinePort connections managed by FactoryGraph.
    /// </summary>
    public interface IFactoryMachine
    {
        bool CanAccept(ProcessingBatch batch);
        bool TryEnqueue(ProcessingBatch batch);
        void TickProcessing(float deltaTime);
        bool TryDequeue(out ProcessingBatch batch);

        /// <summary>Look at the next output batch WITHOUT removing it.</summary>
        bool TryPeek(out ProcessingBatch batch);

        Core.MachineStatus GetStatus();
    }
}
