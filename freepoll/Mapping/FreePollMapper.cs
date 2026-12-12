using freepoll.Models;
using freepoll.ViewModels;
using Riok.Mapperly.Abstractions;

namespace freepoll.Mapping
{
    /// <summary>
    /// Compile-time mappings between the EF models and the view models.
    /// </summary>
    /// <remarks>
    /// Replaces the two AutoMapper profiles (freepoll.AutoMapping and
    /// freepoll.Helpers.AutoMapping -- same class name, different namespaces,
    /// found by assembly scan). Mapperly generates the mapping code at build
    /// time, so an unmapped pair is a compiler diagnostic rather than a runtime
    /// exception, and there is no reflection on the request path.
    ///
    /// Every intentional gap below is spelled out with MapperIgnore*, so what is
    /// deliberately not copied is visible in the source.
    /// </remarks>
    // Mapperly matches member names case-SENSITIVELY by default, where AutoMapper
    // did not. Without this, pairs like name/Name, pollGuid/PollGuid and
    // SurveyId/Surveyid silently stop mapping -- a poll would be saved with a null
    // name. CaseInsensitive restores the previous behaviour; genuinely different
    // names still need an explicit [MapProperty] below.
    [Mapper(PropertyNameMappingStrategy = PropertyNameMappingStrategy.CaseInsensitive)]
    public partial class FreePollMapper
    {
        // ---- Poll ----------------------------------------------------------

        [MapProperty(nameof(NewPollViewModel.status), nameof(Poll.StatusId))]
        [MapProperty(nameof(NewPollViewModel.endDate), nameof(Poll.Enddate))]
        // Options are written to the PollOptions table separately by the caller.
        [MapperIgnoreSource(nameof(NewPollViewModel.options))]
        // Set by the caller/database, not by the request.
        [MapperIgnoreTarget(nameof(Poll.PollId))]
        [MapperIgnoreTarget(nameof(Poll.CreatedBy))]
        [MapperIgnoreTarget(nameof(Poll.CreatedDate))]
        [MapperIgnoreTarget(nameof(Poll.UpdatedBy))]
        [MapperIgnoreTarget(nameof(Poll.UpdatedDate))]
        public partial Poll ToPoll(NewPollViewModel source);

        // PollOptions is loaded from the database by the caller after mapping.
        [MapperIgnoreTarget(nameof(PollViewModel.PollOptions))]
        public partial PollViewModel ToPollViewModel(Poll source);

        // ---- Survey --------------------------------------------------------

        [MapProperty(nameof(NewPollViewModel.status), nameof(Survey.StatusId))]
        [MapProperty(nameof(NewPollViewModel.endDate), nameof(Survey.Enddate))]
        [MapperIgnoreSource(nameof(NewPollViewModel.options))]
        [MapperIgnoreSource(nameof(NewPollViewModel.name))]
        [MapperIgnoreSource(nameof(NewPollViewModel.type))]
        [MapperIgnoreSource(nameof(NewPollViewModel.duplicate))]
        [MapperIgnoreSource(nameof(NewPollViewModel.pollGuid))]
        [MapperIgnoreTarget(nameof(Survey.Surveyid))]
        [MapperIgnoreTarget(nameof(Survey.SurveyGuid))]
        [MapperIgnoreTarget(nameof(Survey.Allowduplicate))]
        [MapperIgnoreTarget(nameof(Survey.Emailidrequired))]
        [MapperIgnoreTarget(nameof(Survey.Enableprevious))]
        [MapperIgnoreTarget(nameof(Survey.Askemail))]
        [MapperIgnoreTarget(nameof(Survey.Endtitle))]
        [MapperIgnoreTarget(nameof(Survey.Welcometitle))]
        [MapperIgnoreTarget(nameof(Survey.Welcomedescription))]
        [MapperIgnoreTarget(nameof(Survey.Welcomeimage))]
        [MapperIgnoreTarget(nameof(Survey.CreatedBy))]
        [MapperIgnoreTarget(nameof(Survey.CreatedDate))]
        [MapperIgnoreTarget(nameof(Survey.UpdatedBy))]
        [MapperIgnoreTarget(nameof(Survey.UpdatedDate))]
        public partial Survey ToSurvey(NewPollViewModel source);

        // Questions are mapped separately by the caller.
        [MapperIgnoreSource(nameof(SurveyViewModel.SurveyQuestions))]
        [MapperIgnoreTarget(nameof(Survey.CreatedBy))]
        [MapperIgnoreTarget(nameof(Survey.CreatedDate))]
        [MapperIgnoreTarget(nameof(Survey.UpdatedBy))]
        [MapperIgnoreTarget(nameof(Survey.UpdatedDate))]
        [MapperIgnoreTarget(nameof(Survey.StatusId))]
        public partial Survey ToSurvey(SurveyViewModel source);

        // Audit columns and status are not surfaced to the client.
        [MapperIgnoreSource(nameof(Survey.CreatedBy))]
        [MapperIgnoreSource(nameof(Survey.CreatedDate))]
        [MapperIgnoreSource(nameof(Survey.UpdatedBy))]
        [MapperIgnoreSource(nameof(Survey.UpdatedDate))]
        [MapperIgnoreSource(nameof(Survey.StatusId))]
        [MapperIgnoreTarget(nameof(SurveyViewModel.SurveyQuestions))]
        public partial SurveyViewModel ToSurveyViewModel(Survey source);

        // ---- Survey questions ----------------------------------------------

        // These exist only on the view model: the client sends/receives them, but
        // they are not columns.
        [MapperIgnoreSource(nameof(SurveyQuestionsViewModel.selectedValues))]
        [MapperIgnoreSource(nameof(SurveyQuestionsViewModel.questiontype))]
        [MapperIgnoreSource(nameof(SurveyQuestionsViewModel.ObjectOptions))]
        [MapperIgnoreSource(nameof(SurveyQuestionsViewModel.Options))]
        public partial SurveyQuestions ToSurveyQuestions(SurveyQuestionsViewModel source);

        [MapperIgnoreTarget(nameof(SurveyQuestionsViewModel.selectedValues))]
        [MapperIgnoreTarget(nameof(SurveyQuestionsViewModel.questiontype))]
        [MapperIgnoreTarget(nameof(SurveyQuestionsViewModel.ObjectOptions))]
        [MapperIgnoreTarget(nameof(SurveyQuestionsViewModel.Options))]
        public partial SurveyQuestionsViewModel ToSurveyQuestionsViewModel(SurveyQuestions source);

        // ---- Feedback ------------------------------------------------------

        // SurveyUserFeedbackViewModel derives from SurveyViewModel; the feedback
        // list is filled in by the caller.
        [MapperIgnoreTarget(nameof(SurveyUserFeedbackViewModel.SurveyFeedbacks))]
        public partial SurveyUserFeedbackViewModel ToSurveyUserFeedbackViewModel(SurveyViewModel source);
    }
}
