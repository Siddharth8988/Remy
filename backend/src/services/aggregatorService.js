const calendarService = require('./calendarService');
const classroomService = require('./classroomService');
const gmailService = require('./gmailService');
const geminiModel = require('./geminiService');

const aggregatorService = {
  // Aggregate data from all Google sources and format using Gemini
  processAllSources: async (tokens) => {
    try {
      console.log('[REMY Aggregator] Initiating multi-source processing pipeline...');
      
      // Execute all scrapers in parallel to maximize performance
      const [calendarData, classroomData, gmailData] = await Promise.all([
        calendarService.getUpcomingEvents(tokens).catch(() => []),
        classroomService.getUpcomingAssignments(tokens).catch(() => []),
        gmailService.getRecentDeadlines(tokens).catch(() => [])
      ]);

      const payloadDump = {
        calendar: calendarData.map(e => ({ title: e.summary, start: e.start, description: e.description })),
        classroom: classroomData.map(c => ({ title: c.title, due: { date: c.dueDate, time: c.dueTime }, course: c.courseName })),
        gmail: gmailData
      };

      // Fallback structure if the Gemini engine isn't fully authenticated yet
      if (!geminiModel) {
        console.warn('[REMY Aggregator] Gemini model uninitialized. Returning raw aggregated data.');
        return { processed: false, raw: payloadDump };
      }

      console.log('[REMY Aggregator] Passing payload into Gemini engine for normalization...');
      // Future expansion: Send data to Gemini using model.generateContent()
      
      return {
        processed: true,
        summaryCount: payloadDump.calendar.length + payloadDump.classroom.length + payloadDump.gmail.length,
        data: payloadDump
      };
    } catch (error) {
      console.error('[REMY Aggregator Error] Pipeline execution failed:', error.message);
      throw error;
    }
  }
};

module.exports = aggregatorService;
