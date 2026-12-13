import { Component } from 'react';
import type { ReactNode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './ui/App';
import './styles.css';

class ErrorBoundary extends Component<{ children: ReactNode }, { message: string }> {
  state = { message: '' };

  static getDerivedStateFromError(error: unknown) {
    return { message: error instanceof Error ? error.message : String(error) };
  }

  render() {
    if (!this.state.message) return this.props.children;
    return <main className="fatal"><h1>편집기를 표시할 수 없습니다</h1><p>{this.state.message}</p>
      <button className="primary" onClick={() => this.setState({ message: '' })}>다시 열기</button></main>;
  }
}

createRoot(document.getElementById('root')!).render(<ErrorBoundary><App /></ErrorBoundary>);
