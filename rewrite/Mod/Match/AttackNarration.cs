using System;

namespace HearthstoneAccess
{
    public class AttackNarration
    {
        private PowerTaskList m_taskList;

        public AttackNarration(PowerTaskList taskList)
        {
            m_taskList = taskList;
        }

        public void OnLaunchAttack()
        {
            try
            {
                PlayNarration.Get().OnAttack(m_taskList);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        internal void OnBattlegroundsFinisherFinished()
        {
            try
            {
                PlayNarration.Get().BattlegroundsOnAttack(m_taskList);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }
    }
}
