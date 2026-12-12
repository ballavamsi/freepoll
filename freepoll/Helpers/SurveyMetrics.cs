using freepoll.Models;

namespace freepoll.Helpers
{
    public partial class SurveyMetrics
    {
        private readonly FreePollDBContext _dBContext;

        public SurveyMetrics(FreePollDBContext dBContext)
        {
            _dBContext = dBContext;
        }
    }
}